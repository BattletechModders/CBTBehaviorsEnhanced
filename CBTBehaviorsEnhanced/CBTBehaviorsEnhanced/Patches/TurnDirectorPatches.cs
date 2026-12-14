using IRBTModUtils;
using IRBTModUtils.Extension;
using System;
using System.Collections.Generic;
using us.frostraptor.modUtils;

namespace CBTBehaviorsEnhanced.Patches
{

    [HarmonyPatch(typeof(TurnDirector), "OnEncounterBegin")]
    public static class TurnDirector_OnEncounterBegin
    {
        public static void Postfix(TurnDirector __instance, MessageCenterMessage message)
        {

            // Remain interleaved until the end of the round. This prevents the case where you immediately get dropped out of combat, then get forced back into it.
            if (__instance != null && __instance.Combat.EncounterLayerData != null)
            {
                __instance.Combat.EncounterLayerData.turnDirectorBehavior = TurnDirectorBehaviorType.RemainInterleaved;
                Mod.Log.Info?.Log("Interleaved mode set to: REMAIN_INTERLEAVED");
            }
            else
            {
                Mod.Log.Warning?.Log("COULD NOT FIND ENCOUNTER_LAYER_DATA - INTERLEAVED FIX CANNOT BE APPLIED!");
            }

            // Check for hull breach biomes
            if (__instance.Combat.MapMetaData == null)
            {
                Mod.Log.Warning?.Log("MAP Metadata WAS NULL, SKIPPING BREACH CHECK");
            }
            else
            {
                switch (__instance.Combat.MapMetaData.biomeSkin)
                {
                    case Biome.BIOMESKIN.lunarVacuum:
                        ModState.BreachCheck = Mod.Config.Breaches.VacuumCheck;
                        Mod.Log.Debug?.Log($"Lunar biome detected - setting breach chance to: {ModState.BreachCheck}");
                        break;
                    case Biome.BIOMESKIN.martianVacuum:
                        ModState.BreachCheck = Mod.Config.Breaches.ThinAtmoCheck;
                        Mod.Log.Debug?.Log($"Martian biome detected - setting breach chance to: {ModState.BreachCheck}");
                        break;
                    default:
                        Mod.Log.Debug?.Log($"Biome of {__instance.Combat.MapMetaData.biomeSkin} detected. No special behaviors.");
                        return;
                }
            }
        }
    }

    [HarmonyPatch(typeof(TurnDirector), "OnTurnActorActivateComplete")]
    public static class TurnDirector_OnTurnActorActivateComplete
    {
        private static void Prefix(ref bool __runOriginal, TurnDirector __instance)
        {
            if (!__runOriginal) return;

            Mod.Log.Trace?.Log($"TD:OTAAC invoked");

            if (__instance.IsMissionOver)
            {
                __runOriginal = false;
                return;
            }

            Mod.Log.Debug?.Log($"TD isInterleaved: {__instance.Combat.TurnDirector.IsInterleaved}  isInterleavePending: {__instance.Combat.TurnDirector.IsInterleavePending}" +
                $"  isNonInterleavePending: {__instance.Combat.TurnDirector.IsNonInterleavePending}");

            foreach (TurnActor turnActor in __instance.TurnActors)
            {
                if (turnActor is Team teamActor)
                {
                    Mod.Log.Debug?.Log($" -- TEAM: {teamActor.Name} --");
                    foreach (AbstractActor actor in teamActor.units)
                    {
                        Mod.Log.Debug?.Log($" ---- UNIT: {actor.DistinctId()}");
                    }
                }
                else if (turnActor is AITeam aiTeam)
                {
                    Mod.Log.Debug?.Log($" -- AI TEAM: {aiTeam.Name} --");
                    foreach (AbstractActor actor in aiTeam.units)
                    {
                        Mod.Log.Debug?.Log($" ---- UNIT: {actor.DistinctId()}");
                    }
                }
                else if ("EFFECT MANAGER SINGLETON".Equals(turnActor.GUID, StringComparison.InvariantCultureIgnoreCase))
                {
                    Mod.Log.Debug?.Log($" -- TEAM: Effect Manager --");
                }
                else
                {
                    Mod.Log.Debug?.Log($" -- TEAM: Unknown team activated! {turnActor.GUID} --");
                }
            }

            List<ITaggedItem> objectsOfType = __instance.Combat.ItemRegistry.GetObjectsOfType(TaggedObjectType.Unit);
            for (int i = 0; i < objectsOfType.Count; i++)
            {
                AbstractActor abstractActor = objectsOfType[i] as AbstractActor;
                if (abstractActor != null && abstractActor.team == null)
                {
                    Mod.Log.Error?.Log($"Unit {CombatantUtils.Label(abstractActor)} has no assigned team!");
                }
            }

            int numUnusedUnitsForCurrentPhase = __instance.TurnActors[__instance.ActiveTurnActorIndex].GetNumUnusedUnitsForCurrentPhase();
            Mod.Log.Info?.Log($"There are {numUnusedUnitsForCurrentPhase} unusedUnits in the current phase");

            // If we are in non-interleaved mode, and there are additional units to active, do so.
            if (!__instance.IsInterleavePending && !__instance.IsInterleaved && numUnusedUnitsForCurrentPhase > 0)
            {
                Mod.Log.Info?.Log("Sending TurnActorActivateMessage");
                __instance.SendTurnActorActivateMessage(__instance.ActiveTurnActorIndex);
            }
            else
            {
                Mod.Log.Debug?.Log("Incrementing ActiveTurnActor");
                __instance.IncrementActiveTurnActor();
            }

            __runOriginal = false;
            return;
        }
    }

    // Intercept the condition where contact has been lost, and shift that logic to the end of the round
    [HarmonyPatch(typeof(TurnDirector), "DoAnyUnitsHaveContactWithEnemy", MethodType.Getter)]
    static class TurnDirector_DoAnyUnitsHaveContactWithEnemy_Getter
    {
        static void Prefix(ref bool __runOriginal, TurnDirector __instance, ref bool __result)
        {
            if (!__runOriginal) return;

            Mod.Log.Trace?.Log($"TD:DAUHCWE_GET - entered.");

            __result = false;

            Mod.Log.Debug?.Log(" == Checking units for contact with enemy ==");
            try
            {
                List<AbstractActor> allActors = SharedState.Combat.AllActors;
                allActors.RemoveAll((AbstractActor x) => x.IsDead || x.IsFlaggedForDeath);
                foreach (AbstractActor actor in allActors)
                {
                    bool hasContact = actor.HasAnyContactWithEnemy;
                    Mod.Log.Debug?.Log($" -- Unit: {actor.DistinctId()} hasContact: {hasContact}  " +
                        $"highestVisLevel => selfCache: {actor?.VisibilityCache?.HighestEnemyContactLevel}  parentCache: {actor?.VisibilityCache?.ParentCache?.HighestEnemyContactLevel}");

                    if (hasContact)
                    {
                        __result = true;
                    }
                }
            }
            catch (Exception e)
            {
                Mod.Log.Warning?.Log("Failed to check contact with enemy successful, will return false!", e);
            }
            Mod.Log.Debug?.Log(" == DONE ==");

            __runOriginal = false;            
        }
    }

    // Intercept the condition where contact has been lost, and shift that logic to the end of the round
    [HarmonyPatch(typeof(TurnDirector), "NotifyContact")]
    public static class TurnDirector_NotifyContact
    {
        public static void Prefix(ref bool __runOriginal, TurnDirector __instance, VisibilityLevel contactLevel)
        {
            if (!__runOriginal) return;

            Mod.Log.Trace?.Log($"TD:NC - entered.");
            if (__instance.IsInterleaved && contactLevel == VisibilityLevel.None && !__instance.DoAnyUnitsHaveContactWithEnemy)
            {
                Mod.Log.Info?.Log("Intercepting lostContact state, allowing remainder of actors to move.");
                __runOriginal = false;
            }
        }
    }

    // Intercept the condition where contact has been lost, and shift that logic to the beginning of a turn.
    [HarmonyPatch(typeof(TurnDirector), "EndCurrentRound")]
    [HarmonyAfter("io.mission.modrepuation", "io.mission.activatablecomponents")]
    public static class TurnDirector_EndCurrentRound
    {
        public static void Postfix(TurnDirector __instance)
        {
            Mod.Log.Trace?.Log($"TD:ECR - entered.");

            Mod.Log.Info?.Log($"ON ROUND END: isInterleaved: {__instance.Combat.TurnDirector.IsInterleaved}  " +
                $"isInterleavePending: {__instance.Combat.TurnDirector.IsInterleavePending}  " +
                $"isNonInterleavePending: {__instance.Combat.TurnDirector.IsNonInterleavePending}");
            if (__instance.IsInterleaved && !__instance.DoAnyUnitsHaveContactWithEnemy)
            {
                bool hasContact = __instance.DoAnyUnitsHaveContactWithEnemy;
                if (!hasContact)
                {
                    Mod.Log.Info?.Log("No actors have contact, returning to non-interleaved mode.");

                    __instance.IsInterleaved = false;

                    __instance.Combat.MessageCenter.PublishMessage(new LostContactMessage());
                    return;
                }
            }
        }
    }

    // Because we've intercepted this, we can safely change to non-interleaved mode
    [HarmonyPatch(typeof(TurnDirector), "OnLostContact")]
    public static class TurnDirector_OnLostContact
    {
        public static void Postfix(TurnDirector __instance)
        {
            Mod.Log.Trace?.Log($"TD:OLC - entered.");

            Mod.Log.Info?.Log($"TD isInterleaved: {__instance.Combat.TurnDirector.IsInterleaved}  isInterleavePending: {__instance.Combat.TurnDirector.IsInterleavePending}" +
                $"  isNonInterleavePending: {__instance.Combat.TurnDirector.IsNonInterleavePending}");
            Mod.Log.Info?.Log("Changing interleaved type!");

            __instance.Combat.MessageCenter.PublishMessage(new InterleaveChangedMessage());
        }
    }
}
