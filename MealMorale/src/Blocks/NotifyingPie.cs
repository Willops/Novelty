using System.Text;
using DietaryNovelty.src.EntityBehaviors;
using Vintagestory.API.Common;
using Vintagestory.GameContent;

namespace DietaryNovelty.Blocks;

class NotifyingPie : BlockPie {
  public override float Consume(IWorldAccessor world, IPlayer eatingPlayer,
                                ItemSlot inSlot, ItemStack[] contentStacks,
                                float remainingServings,
                                bool mulwithStackSize) {
        EntityBehaviorHunger hunger = eatingPlayer.Entity.GetBehavior<EntityBehaviorHunger>();

        float satGain = hunger.MaxSaturation - hunger.Saturation;

        UpdateFoodNovelties behavior =
        eatingPlayer.Entity.GetBehavior<UpdateFoodNovelties>();
    behavior?.SetCurrentFood(inSlot?.Itemstack, satGain);
    float remaining = base.Consume(world, eatingPlayer, inSlot, contentStacks,
                                   remainingServings, mulwithStackSize);
    behavior?.SetCurrentFood(null, 0);
    return remaining;
  }

  public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc,
                                       IWorldAccessor world,
                                       bool withDebugInfo) {
    base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
    // The base class skips calling the behaviors. So call all the behaviors
    // after getting the base text, so that the ShowPoints behavior is called.
    foreach (var bh in CollectibleBehaviors) {
      bh.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
    }
  }
}
