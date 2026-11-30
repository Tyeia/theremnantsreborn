using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Client;
using Vintagestory.API.Server;
using Vintagestory.GameContent;
using HarmonyLib;
using System;
using System.Linq;
using System.Collections.Generic;

namespace theremnantsreborn;

public class theremnantsrebornModSystem : ModSystem
{

}

[HarmonyPatch(typeof(CharacterSystem), "setCharacterClass")]
public class CharacterSystem_setCharacterClass_Patch
{
    static bool Prefix(EntityPlayer eplayer, string classCode, CharacterSystem __instance, ICoreAPI ___api, ICoreClientAPI ___capi, bool initializeGear = true)
    {
        CharacterClass charclass = __instance.characterClasses.FirstOrDefault(c => c.Code == classCode);
        ICoreAPI api = ___api;
        ICoreClientAPI capi = ___capi;
        if (charclass == null) throw new ArgumentException("Not a valid character class code!");

        eplayer.WatchedAttributes.SetString("characterClass", charclass.Code);

        if (initializeGear)
        {
            var bh = eplayer.GetBehavior<EntityBehaviorPlayerInventory>();
            var essr = capi?.World.Player.Entity.Properties.Client.Renderer as EntityShapeRenderer;

            bh.doReloadShapeAndSkin = false;

            IInventory inv = bh.Inventory;
            if (inv != null)
            {
                for (int i = 0; i < inv.Count; i++)
                {
                    if (i >= 12) break; // Armor
                    /*if (!inv.Empty)
                    {
                        api.World.SpawnItemEntity(player.GearInventory[i].TakeOutWhole(), player.Pos.XYZ);
                    }*/
                    inv[i].Itemstack = null;
                }


                foreach (var jstack in charclass.Gear)
                {
                    // no idea why this is needed here, it yields the wrong item otherwise
                    if (!jstack.Resolve(api.World, "character class gear", false))
                    {
                        api.World.Logger.Warning("Unable to resolve character class gear " + jstack.Type + " with code " + jstack.Code + " item/block does not seem to exist. Will ignore.");
                        continue;
                    }

                    ItemStack stack = jstack.ResolvedItemstack?.Clone();
                    if (stack == null) continue;

                    EnumCharacterDressType dressType = EnumCharacterDressType.Unknown;
                    if (stack.Collectible.GetCollectibleInterface<IWearableStatsSupplier>() is IWearableStatsSupplier wearableStats)
                    {
                        dressType = wearableStats.GetDressType(new DummySlot(stack));
                    }
                    else
                    {
                        string strdress = stack.ItemAttributes["clothescategory"].AsString();
                        if(!Enum.TryParse(strdress, true, out dressType))
                        {
                            dressType = EnumCharacterDressType.Unknown;
                        }
                        
                    }

                    if (dressType == EnumCharacterDressType.Unknown)
                    {
                        eplayer.TryGiveItemStack(stack);
                        continue;
                    }

                    inv[(int)dressType].Itemstack = stack;
                    inv[(int)dressType].MarkDirty();
                }

                if (essr != null)
                {
                    bh.doReloadShapeAndSkin = true;
                    essr.TesselateShape();
                }
            }
        }

        applyTraitAttributes(eplayer,__instance);
        return false;
    }

    static void applyTraitAttributes(EntityPlayer eplr,CharacterSystem __instance)
    {
        string classcode = eplr.WatchedAttributes.GetString("characterClass");
        var TraitsByCode = __instance.TraitsByCode;
        CharacterClass characterClass = __instance.characterClasses.FirstOrDefault((CharacterClass c) => c.Code == classcode);
        if (characterClass == null)
        {
            throw new ArgumentException("Not a valid character class code!");
        }

        foreach (KeyValuePair<string, EntityFloatStats> stat in eplr.Stats)
        {
            foreach (KeyValuePair<string, EntityStat<float>> item in stat.Value.ValuesByKey)
            {
                if (item.Key == "trait")
                {
                    stat.Value.Remove(item.Key);
                    break;
                }
            }
        }

        string[] stringArray = eplr.WatchedAttributes.GetStringArray("extraTraits");
        IEnumerable<string> enumerable;
        if (stringArray != null)
        {
            enumerable = characterClass.Traits.Concat(stringArray);
        }
        else
        {
            IEnumerable<string> enumerable2 = characterClass.Traits;
            enumerable = enumerable2;
        }

        foreach (string item2 in enumerable)
        {
            if (!TraitsByCode.TryGetValue(item2, out var value))
            {
                continue;
            }

            foreach (KeyValuePair<string, double> attribute in value.Attributes)
            {
                string key = attribute.Key;
                double value2 = attribute.Value;
                eplr.Stats.Set(key, "trait", (float)value2, persistent: true);
                if (value.AttributeBlendTypes != null && value.AttributeBlendTypes.TryGetValue(key, out var value3))
                {
                    eplr.Stats[key].BlendType = value3;
                }
            }
        }

        EntityBehaviorHealth? behavior = ((Entity)eplr).GetBehavior<EntityBehaviorHealth>();
        if (behavior != null)
        {
            behavior.MarkDirty();
        }
    }
}