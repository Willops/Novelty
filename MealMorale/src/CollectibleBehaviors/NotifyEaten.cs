
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using DietaryNovelty.src.EntityBehaviors;
using Vintagestory.API.Datastructures;

namespace DietaryNovelty.src.CollectibleBehaviors;

public class NotifyEaten : CollectibleBehavior
{
    public NotifyEaten(CollectibleObject collObj) : base(collObj) { }
    private ICoreAPI _api;

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        _api = api;
    }

    public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot,
                                            EntityAgent byEntity,
                                            BlockSelection blockSel,
                                            EntitySelection entitySel,
                                            ref EnumHandling handling)
    {
        base.OnHeldInteractStop(secondsUsed, slot, byEntity, blockSel, entitySel,
                                ref handling);

        //check if we've finished using whatever held item we have, then set our current "food"
        //to it in case it has saturation
        if (secondsUsed >= 0.95f)
        {
            EntityBehaviorHunger hunger = byEntity.GetBehavior<EntityBehaviorHunger>();

            if (hunger != null)
            {
                float totalHunger = hunger.Saturation;
                float extraMaxHunger = 0;

                //integration with Expanded Stomach
                ITreeAttribute expandedStomach = byEntity.WatchedAttributes.GetTreeAttribute("expandedStomach");
                if (expandedStomach != null)
                {
                    totalHunger += expandedStomach.GetFloat("expandedStomachMeter", 0);
                    extraMaxHunger = expandedStomach.GetInt("stomachSize", 500);
                }

                byEntity.GetBehavior<UpdateFoodNovelties>()?.SetCurrentFood(
              slot?.Itemstack, (hunger.MaxSaturation + extraMaxHunger) - totalHunger);
            }
        }
    }
}
