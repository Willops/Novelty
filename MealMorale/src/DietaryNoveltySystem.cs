using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

using HarmonyLib;

using Newtonsoft.Json.Linq;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using DietaryNovelty.src.CollectibleBehaviors;
using DietaryNovelty.src.EntityBehaviors;
using DietaryNovelty.Blocks;
using DietaryNovelty.CollectibleBehaviors;
using System.Collections;

namespace DietaryNovelty
{

    public class DietaryNoveltySystem : ModSystem
    {
        private ICoreAPI _api;
        private Harmony _harmony;
        public static string Domain { get; private set; }

        public Dictionary<string, string> autogenConfig = new Dictionary<string, string>();
        public Dictionary<string, string[]> manualConfig = new Dictionary<string, string[]>();
        public Dictionary<string, float> settingsConfig = new Dictionary<string, float>();

        public override double ExecuteOrder()
        {
            // This must be greater than RecipeRegistrySystem.ExecuteOrder(), which is
            // 0.6.
            //
            // This must be greater than ACulinaryArtillery's order
            // (ACARecipeRegistrySystem.ExecuteOrder()), which is 1.0.
            return 1.1;
        }
        public override void Start(ICoreAPI api)
        {
            Domain = Mod.Info.ModID;
            base.Start(api);

            string patchId = Mod.Info.ModID;
            if (!Harmony.HasAnyPatches(patchId))
            {
                _harmony = new Harmony(patchId);
                _harmony.PatchAll();
            }

            _api = api;
            //register behaviors so the code inside their classes will be run
            api.RegisterCollectibleBehaviorClass("noveltynotifyeaten", typeof(NotifyEaten));
            api.RegisterCollectibleBehaviorClass("noveltyshowpoints", typeof(ShowPoints));
            api.RegisterEntityBehaviorClass("updatefoodnovelties",
                                    typeof(UpdateFoodNovelties));

            //register json patches so the code inside their classes will be called when eating
            api.RegisterBlockClass(nameof(NotifyingMeal), typeof(NotifyingMeal));
            api.RegisterBlockClass(nameof(NotifyingPie), typeof(NotifyingPie));
        }

        public override void StartServerSide(ICoreServerAPI api)
        {
            base.StartServerSide(api);
        }

        public override void StartClientSide(ICoreClientAPI api)
        {
            base.StartClientSide(api);
            //create a new instance of PlayerStatsDialog for the extra GUI of the novelty bar
            _ = new PlayerStatsDialog(api);
        }

        public override void AssetsFinalize(ICoreAPI api)
        {
            base.AssetsFinalize(api);

            //grab the config files from their predetermined paths
            autogenConfig = api.Assets
                           .Get(new AssetLocation(
                               "dietarynovelty", "config/noveltyautogenconfig.json"))
                           .ToObject<Dictionary<string,string>>();

            manualConfig = api.Assets
                           .Get(new AssetLocation(
                               "dietarynovelty", "config/manualnoveltygroups.json"))
                           .ToObject<Dictionary<string, string[]>>();

            settingsConfig = api.Assets
                           .Get(new AssetLocation(
                               "dietarynovelty", "config/settingsconfig.json"))
                           .ToObject<Dictionary<string, float>>();

            //append the NotifyEaten behavior to every item with nutrition properties
            if (api is ICoreServerAPI sapi)
            {
                foreach (CollectibleObject c in sapi.World.Collectibles)
                {
                    if (c.NutritionProps != null ||
                        c.GetType().GetMethod("GetNutritionProperties").DeclaringType !=
                            typeof(CollectibleObject))
                    {
                        c.CollectibleBehaviors =
                            c.CollectibleBehaviors.Append(new NotifyEaten(c));
                        
                    }
                }

                //append the player behavior for updating novelty
                EntityProperties playerProperties =
                sapi.World.GetEntityType(GlobalConstants.EntityPlayerTypeCode);
                playerProperties.Server.BehaviorsAsJsonObj =
                    playerProperties.Server.BehaviorsAsJsonObj.Append(
                        JsonObject.FromJson("{ code: \"updatefoodnovelties\" }"));
            }
            //append show points to every item that has nutrition props or could be used in a meal
            if (api is ICoreClientAPI capi)
            {
                foreach (CollectibleObject c in capi.World.Collectibles)
                {
                    if (ShouldAddShowPointsBehavior(c))
                    {
                        c.CollectibleBehaviors =
                            c.CollectibleBehaviors.Append(new ShowPoints(c));
                    }
                }
            }
        }

        private static bool ShouldAddShowPointsBehavior(CollectibleObject c)
        {
            //check for meal foods like eggs and soybeans
            JsonObject props = c.Attributes?["nutritionPropsWhenInMeal"];

            if (props?.Exists == true)
            {
                return true;
            }
            else
            {
                // The second condition handles containers with edible liquids.
                return c.NutritionProps != null ||
                       c.GetType().GetMethod("GetNutritionProperties").DeclaringType !=
                           typeof(CollectibleObject);
            }
        }
        public override void Dispose()
        {
            base.Dispose();

            _harmony?.UnpatchAll(_harmony.Id);
        }

    }
}
