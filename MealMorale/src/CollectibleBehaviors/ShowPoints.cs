using DietaryNovelty.src.EntityBehaviors;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;

namespace DietaryNovelty.CollectibleBehaviors;

/// <summary>
/// Show the available Novelty points for the item in the item info. This
/// behavior should only be installed on the client side.
/// </summary>
public class ShowPoints : CollectibleBehavior {
  public ShowPoints(CollectibleObject collObj) : base(collObj) {}

  public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc,
                                       IWorldAccessor world,
                                       bool withDebugInfo) {
    if (world.Api is not ICoreClientAPI capi) {
      // This should only be called on the client side, but return here in case
      // someone accidentally added this behavior on the server side.
      return;
    }
    ITreeAttribute modData =
        FoodNovelty.GetModData(capi.World.Player.Entity);
    DietaryNoveltySystem novelty = capi.ModLoader.GetModSystem<DietaryNoveltySystem>();

        ItemStack food = inSlot.Itemstack;

        //make sure the slot has an item in it, and make sure it's a valid food item
        if (food != null && FoodNovelty.CheckIsFood(food, world, capi.World.Player.Entity))
        {
            //get all applicable novelty groups from the item
            Dictionary<string, float> noveltyValues = FoodNovelty.GetItemstackNovelties(inSlot.Itemstack, novelty, modData);
            foreach (KeyValuePair<string, float> noveltyValue in noveltyValues)
            {
                //round the novelty to a single decimal point
                float roundedNovelty = MathF.Round(FoodNovelty.GetFoodcodeNovelty(noveltyValue.Key, modData, novelty), 1);
                //check to see if this food code segment has an entry in our lang fine
                string foodname = Lang.GetIfExists("dietarynovelty:" + noveltyValue.Key);
                if (foodname == null)
                {
                    //if not, just capitalize the code segment and use that instead
                    foodname = char.ToUpper(noveltyValue.Key[0]) + noveltyValue.Key.Substring(1);
                }
                //add the extra text to the mouse over box
                dsc.AppendLine(foodname + " " + Lang.Get("dietarynovelty:playerinfo-nutrition-novelty") + ": " + roundedNovelty + "/" + novelty.settingsConfig["noveltymaximum"]);
            }
        }
    }
}
