using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace DietaryNovelty.src.EntityBehaviors;

class UpdateFoodNovelties : EntityBehavior
{
    private ItemStack _eating = null;
    private float _missingSaturation = 0;
    private DietaryNoveltySystem modSystem = null;
    private EntityBehaviorHunger hunger = null;
    private double prevElapsedHours = double.MaxValue;
    private float prevSat = 0;
    private float totalSatLostSinceLastUpdate = 0;

    public UpdateFoodNovelties(Entity entity) : base(entity) { }

    public override string PropertyName() { return "updatenovelties"; }

    public override void AfterInitialized(bool onFirstSpawn)
    {
        base.AfterInitialized(onFirstSpawn);

        prevElapsedHours = entity.World.Calendar.ElapsedHours;
        hunger = entity.GetBehavior<EntityBehaviorHunger>();
        prevSat = hunger.Saturation;

        modSystem = GetDietaryNoveltySystem();
        MarkDirty();
    }

    public void SetCurrentFood(ItemStack food, float missingSaturation)
    {
        _eating = food;
        _missingSaturation = missingSaturation;
        //IServerPlayer player = (IServerPlayer)((EntityPlayer)entity).Player;
        /*player.SendMessage(
                 GlobalConstants.InfoLogChatGroup,
                 Lang.Get("game:item-grain-rice"),
                 EnumChatType.Notification);
        /*
        if (_eating != null)
        {
            ITreeAttribute contents = food.Attributes.GetTreeAttribute("contents");

            if (contents != null)
            {
                foreach (var item in contents)
                {
                    var stack = item.Value.GetValue() as ItemStack;
                    player.SendMessage(
                  GlobalConstants.InfoLogChatGroup,
                  "Food eaten: " + stack.Collectible.Code,
                  EnumChatType.Notification);
                }
            }
            else
            {
                player.SendMessage(
                  GlobalConstants.InfoLogChatGroup,
                  "Food eaten: " + food.Collectible.Code,
                  EnumChatType.Notification);
            }
        }
        */

    }

    public override void OnEntityReceiveSaturation(
        float saturation, EnumFoodCategory foodCat = EnumFoodCategory.Unknown,
        float saturationLossDelay = 10, float nutritionGainMultiplier = 1)
    {

        base.OnEntityReceiveSaturation(saturation, foodCat, saturationLossDelay,
                                       nutritionGainMultiplier);

        //make sure we can't gain more saturation than the hunger bar is missing
        float satGain = Math.Min(_missingSaturation, saturation);

        //restore novelty to every food based on saturation gained
        FoodNovelty.RestoreFoodNovelty(satGain, FoodNovelty.GetModData(entity), modSystem);

        //make sure we haven't already eaten this item
        if (_eating != null)
        {
            //attepmt to get the contents out of what we're holding (bowl meals, pies, etc)
            ITreeAttribute contents = _eating.Attributes.GetTreeAttribute("contents");

            //if the item is a container, check to see if it's holding food
            if (contents != null)
            {
                //if there's more than one item in this container, split the saturation gained
                //proportionally among how much saturation each ingredient provides
                if (contents.Count > 1)
                {
                    Dictionary<string, float> satRatios = new Dictionary<string, float>();
                    float totalSat = 0;
                    foreach (var item in contents)
                    {
                        ItemStack stack = (ItemStack)(item.Value.GetValue());
                        if (stack != null)
                        {
                            FoodNutritionProperties nutritionProps = stack.Collectible.Attributes?["nutritionPropsWhenInMeal"].AsObject<FoodNutritionProperties>();
                            if (nutritionProps != null)
                            {
                                if (!satRatios.ContainsKey(stack.Collectible.Code))
                                {
                                    satRatios[stack.Collectible.Code] = nutritionProps.Satiety;
                                }
                                else
                                {
                                    satRatios[stack.Collectible.Code] += nutritionProps.Satiety;
                                }
                                totalSat += nutritionProps.Satiety;
                            }
                        }
                    }
                    foreach (KeyValuePair<string, float> sat in satRatios)
                    {
                        string[] foodcodes = FoodNovelty.SplitFoodCode(sat.Key, modSystem);
                        foreach (string foodcode in foodcodes)
                        {
                            OnFoodEaten(foodcode, satGain * (sat.Value / totalSat));
                        }
                    }
                }
                //if there's just one thing in the container, just assign novelty normally
                else
                {
                    foreach (var item in contents)
                    {
                        ItemStack stack = (ItemStack)(item.Value.GetValue());
                        if (stack != null)
                        {
                            string[] foodcodes = FoodNovelty.SplitFoodCode(stack.Collectible.Code, modSystem);
                            foreach (string foodcode in foodcodes)
                            {
                                OnFoodEaten(foodcode, satGain);
                            }
                        }
                    }
                }
                //check the code of the container itself to see if it should provide novelty
                string[] containerCodes = FoodNovelty.SplitContainerCode(_eating.Collectible.Code, modSystem);
                foreach (string containerCode in containerCodes)
                {
                    OnFoodEaten(containerCode, satGain);
                }
            }
            //if it's not a container, just assign novelty directly based on it's item code
            else
            {
                string[] foodcodes = FoodNovelty.SplitFoodCode(_eating.Collectible.Code, modSystem);
                foreach (string foodcode in foodcodes)
                {
                    OnFoodEaten(foodcode, satGain);
                }
            }
        }
    }

    public void OnFoodEaten(string foodcode, float saturationGain)
    {
        //remove novelty from the food and add it to the novelty bar
        FoodNovelty.TakeFoodNovelty(foodcode, saturationGain, FoodNovelty.GetModData(entity), modSystem);

        //mark the system as needing an update
        MarkDirty();
    }

   
    public override void OnEntityDeath(DamageSource source)
    {
        //when the player dies, reduce their total novelty based on the config setting
        ITreeAttribute moddata = FoodNovelty.GetModData(entity);
        float currNovelty = FoodNovelty.GetPlayerNovelty(moddata);
        moddata.SetFloat("playernovelty", currNovelty * (1 - modSystem.settingsConfig["noveltydeathloss"]));

        MarkDirty();

        base.OnEntityDeath(source);
    }
    public override void OnGameTick(float deltaTime)
    {
        float totalHunger = hunger.Saturation;

        //manual integration with Expanded Stomach
        ITreeAttribute expandedStomach = entity.WatchedAttributes.GetTreeAttribute("expandedStomach");
        if (expandedStomach != null)
        {
            totalHunger += expandedStomach.GetFloat("expandedStomachMeter", 0);
        }

        //if we've lost saturation add it to the total since the last update
        if (prevSat > totalHunger)
        {
            totalSatLostSinceLastUpdate += prevSat - totalHunger;
        }
        prevSat = totalHunger;

        //since updating watchedattributes involves sending packets to the server, we should
        //try to make updates as infrequent as possible. Only tick the novelty bar down after
        //more than 15 ingame minutes have passed

        //this technically creates a cheese where relogging every ingame hour will prevent your
        //novelty from decaying
        double satMultiplier = totalSatLostSinceLastUpdate / 1500f;
        if (entity.World.Calendar.ElapsedHours - prevElapsedHours > 0.25)
        {
            prevElapsedHours = entity.World.Calendar.ElapsedHours;
            totalSatLostSinceLastUpdate = 0;

            ITreeAttribute moddata = FoodNovelty.GetModData(entity);
            float totalNovelty = FoodNovelty.GetPlayerNovelty(moddata);

            //update the buffs based on the config settings
            entity.Stats.Set("meleeWeaponsDamage", "noveltybonus", modSystem.settingsConfig["damagebuff"] * Math.Min(totalNovelty / 90f, 1), true);
            entity.Stats.Set("rangedWeaponsDamage", "noveltybonus", modSystem.settingsConfig["damagebuff"] * Math.Min(totalNovelty / 90f, 1), true);
            entity.Stats.Set("miningSpeedMul", "noveltybonus", modSystem.settingsConfig["miningbuff"] * Math.Min(totalNovelty / 90f, 1), true);

            //tick down the bar based on the config settings and saturation lost
            float newNovelty = Math.Max(totalNovelty - ((modSystem.settingsConfig["noveltydecayrate"] * (totalNovelty / 100)) * (float)satMultiplier), 0);
            moddata.SetFloat("playernovelty", newNovelty);

            MarkDirty();
        }

        base.OnGameTick(deltaTime);
    }

    //mark the watchedattributes as needing an update
    public void MarkDirty()
    {
        entity.WatchedAttributes.MarkPathDirty(FoodNovelty.ModDataPath);
    }

    public DietaryNoveltySystem GetDietaryNoveltySystem()
    {
        return entity.Api.ModLoader.GetModSystem<DietaryNoveltySystem>();
    }
}
