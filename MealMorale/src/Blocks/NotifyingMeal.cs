using System.Text;
using DietaryNovelty.src.EntityBehaviors;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;

namespace DietaryNovelty.Blocks;

class NotifyingMeal : BlockMeal {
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
}
