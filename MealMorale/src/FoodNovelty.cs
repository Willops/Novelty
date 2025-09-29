using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Common;
using HarmonyLib;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Config;
using System.Collections;
using static Vintagestory.Server.Timer;

namespace DietaryNovelty
{
    internal class FoodNovelty
    {
        public static readonly string ModDataPath = "dietaryNovelty";

        public static ITreeAttribute GetModData(Entity entity)
        {
            return entity.WatchedAttributes.GetOrAddTreeAttribute(ModDataPath);
        }

        public static float TakeFoodNovelty(string foodKey, float satGain, ITreeAttribute moddata, DietaryNoveltySystem system)
        {
            //get the list of all food items the player has eaten
            ITreeAttribute foodNovelties = moddata.GetOrAddTreeAttribute("foodnovelty");

            //scale the novelty lost to the amount of saturation gained
            float saturationMultiplier = satGain / 1500f;

            //get novelty from the specified key
            float startingNovelty = GetFoodcodeNovelty(foodKey, moddata, system);

            //this is a calculation for infinite compound interest,
            //to ensure the same total sat value will give the same novelty regardless
            //of how many steps it's eaten in
            float noveltyLoss = -0.69f * saturationMultiplier * system.settingsConfig["noveltytakenmultiplier"];

            float newNovelty = startingNovelty * MathF.Pow(MathF.E, noveltyLoss);

            //the player gains novelty equal to what the food lost
            float noveltyGain = startingNovelty - newNovelty;

            //set the new novelty value, this should never calculate as below 0 or above max, but clamp it just in case
            foodNovelties.SetFloat(foodKey, Math.Clamp(newNovelty, 0, system.settingsConfig["noveltymaximum"]));

            //grab and set the player's total novelty value
            float currentNovelty = GetPlayerNovelty(moddata);

            moddata.SetFloat("playernovelty", Math.Min(currentNovelty + noveltyGain, 100.0f));

            return noveltyGain;

        }

        public static void RestoreFoodNovelty(float satGain, ITreeAttribute moddata, DietaryNoveltySystem system)
        {
            //get the list of all food items the player has eaten
            ITreeAttribute foodNovelties = moddata.GetOrAddTreeAttribute("foodnovelty");

            //scale the novelty restored to the amount of saturation gained
            float saturationMultiplier = satGain / 1500f;

            //restore novelty to every food the player has eaten, based on the saturation gained
            foreach (var item in foodNovelties)
            {
                float value = foodNovelties.GetFloat(item.Key) + (saturationMultiplier * system.settingsConfig["noveltyrestoredrate"]);
                value = Math.Clamp(value, 0.0f, system.settingsConfig["noveltymaximum"]);
                foodNovelties.SetFloat(item.Key, value);
            }
        }

        public static float GetPlayerNovelty(ITreeAttribute moddata)
        {
            //fetch the player novelty from the player's watchedattributes
            float? playerTryNovelty = moddata.TryGetFloat("playernovelty");
            float novelty = 0;
            if (playerTryNovelty == null)
            {
                moddata.SetFloat("playernovelty", 0);
            }
            else
            {
                novelty = playerTryNovelty.Value;
            }
            return novelty;
        }

        public static float GetFoodcodeNovelty(string foodKey, ITreeAttribute moddata, DietaryNoveltySystem system)
        {
            //get the novelty of a novelty group, if it doesn't exist, add it at max value
            ITreeAttribute foodNovelties = moddata.GetOrAddTreeAttribute("foodnovelty");
            float? tryNovelty = foodNovelties.TryGetFloat(foodKey);
            float startingNovelty = 0;
            if (tryNovelty != null)
            {
                float novelty = tryNovelty.Value;
                startingNovelty = novelty;
            }
            else
            {
                startingNovelty = system.settingsConfig["noveltymaximum"];
                foodNovelties.SetFloat(foodKey, system.settingsConfig["noveltymaximum"]);
            }
            return startingNovelty;
        }

        public static Dictionary<string, float> GetItemstackNovelties(ItemStack food, DietaryNoveltySystem modSystem, ITreeAttribute modData)
        {
            //mostly for the showpoints behavior, starting with any itemstack return
            //all of its novelty groups and their values among the item and any contents
            ITreeAttribute contents = food.Attributes.GetTreeAttribute("contents");

            Dictionary<string, float> noveltyValues = new Dictionary<string, float>();
            //split apart the food if it's multipart
            if (contents != null)
            {
                string[] containerCodes = SplitContainerCode(food.Collectible.Code, modSystem);
                foreach (string containerCode in containerCodes)
                {
                    noveltyValues[containerCode] = GetFoodcodeNovelty(containerCode, modData, modSystem);
                }

                foreach (var item in contents)
                {
                    ItemStack stack = item.Value.GetValue() as ItemStack;
                    if (stack != null)
                    {
                        string[] foodcodes = SplitFoodCode(stack.Collectible.Code, modSystem);
                        foreach (string foodcode in foodcodes)
                        {
                            noveltyValues[foodcode] = GetFoodcodeNovelty(foodcode, modData, modSystem);
                        }
                    }
                }

            }
            //otherwise just grab novelty directly
            else
            {
                string[] foodcodes = SplitFoodCode(food.Collectible.Code, modSystem);
                foreach (string foodcode in foodcodes)
                {
                    noveltyValues[foodcode] = GetFoodcodeNovelty(foodcode, modData, modSystem);
                }
            }

            return noveltyValues;
        }

        public static string[] SplitFoodCode(string foodcode, DietaryNoveltySystem modSystem)
        {
            //splits up a item code into segments based on the dashed line

            //remove the code location (in most cases "game:")
            string subFoodcode = foodcode.Substring(foodcode.IndexOf(':') + 1);
            string[] foodcodes;
            List<string> newfoodcodes = new List<string>();

            //before anything, check to see if this code has a manual definition and use that
            if (modSystem.manualConfig.ContainsKey(subFoodcode) && modSystem.manualConfig[subFoodcode] != null)
            {
                newfoodcodes = modSystem.manualConfig[subFoodcode].ToList();
            }
            //if not, split the code up and run it through the autogen config
            else
            {
                foodcodes = subFoodcode.Split('-');

                foreach (string code in foodcodes)
                {
                    string newcode = code;
                    if (modSystem.autogenConfig.ContainsKey(newcode))
                    {
                        //if the code segment is marked "ignore" in the config, skip it
                        if (modSystem.autogenConfig[newcode].Equals("ignore"))
                        {
                            continue;
                        }
                        //if the code segment is marked as "parse", attempt to parse the english
                        //translation and use that to assign novelty groups. This is mostly for
                        //alcohols that can't be further subdivided by item code
                        else if (modSystem.autogenConfig[newcode].Equals("parse"))
                        {
                            string[] itemNames = Lang.GetL("en", foodcode.Insert(foodcode.IndexOf(':') + 1, "item-")).Split(' ');

                            foreach (string itemName in itemNames)
                            {
                                //check for any words marked "parsing:" in the config
                                if (modSystem.autogenConfig.ContainsKey("parsing:" + itemName.ToLower()))
                                {
                                    newcode = modSystem.autogenConfig["parsing:" + itemName.ToLower()];
                                }
                            }
                        }
                        //if we're not parsing this code segment, and it's not ignored, attempt
                        //to transform it into a different novelty group if it's defined in the config
                        else
                        {
                            newcode = modSystem.autogenConfig[newcode];
                        }
                    }
                    //add the code segment to the list as a new novelty group
                    //if newcode wasn't ignored, parsed, or transformed, then the new novelty group
                    //will just be the item code segment
                    newfoodcodes.Add(newcode);
                }
            }
            return newfoodcodes.ToArray();
        }

        public static string[] SplitContainerCode(string containercode, DietaryNoveltySystem modSystem)
        {
            //special logic for item containers, which should be ignored by default for novelty
            //groups, and only assigned groups as an exception, like pies
            string subFoodcode = containercode.Substring(containercode.IndexOf(':') + 1);
            string[] containercodes;
            List<string> newContainercodes = new List<string>();

            if (modSystem.manualConfig.ContainsKey(subFoodcode) && modSystem.manualConfig[subFoodcode] != null)
            {
                newContainercodes = modSystem.manualConfig[subFoodcode].ToList();
            }
            else
            {
                containercodes = subFoodcode.Split('-');

                foreach (string code in containercodes)
                {
                    string newcode = code;
                    if (modSystem.autogenConfig.ContainsKey(newcode))
                    {
                        if (modSystem.autogenConfig[newcode] == "include")
                        {
                            newContainercodes.Add(newcode);
                        }
                    }
                }
            }
            return newContainercodes.ToArray();
        }

        public static bool CheckIsFood(ItemStack food, IWorldAccessor world, Entity entity)
        {
            //check if this item has saturation or could be used in a meal, or if any of its
            //contents have saturation or could be used in a meal
            ITreeAttribute contents = food.Attributes.GetTreeAttribute("contents");

            JsonObject props = food.Collectible.Attributes?["nutritionPropsWhenInMeal"];
            if (props?.Exists == true)
            {
                return true;
            }
            else if (food.Collectible.GetNutritionProperties(world, food, entity) != null && food.Collectible.GetNutritionProperties(world, food, entity).Satiety > 0)
            {
                return true;
            }
            else if (contents != null)
            {
                bool containsFoodItem = false;
                foreach (var item in contents)
                {
                    var stack = item.Value.GetValue() as ItemStack;
                    if (stack != null)
                    {
                        if (stack.Collectible.GetNutritionProperties(world, food, entity) != null && stack.Collectible.GetNutritionProperties(world, food, entity).Satiety > 0)
                        {
                            containsFoodItem = true;
                            break;
                        }
                        JsonObject props2 = stack.Collectible.Attributes?["nutritionPropsWhenInMeal"];
                        if (props2?.Exists == true)
                        {
                            containsFoodItem = true;
                            break;
                        }
                    }
                }
                return containsFoodItem;
            }
            else
            {
                return false;
            }
        }
    }
}
