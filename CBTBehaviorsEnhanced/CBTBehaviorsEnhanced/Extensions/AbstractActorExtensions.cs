using IRBTModUtils;
using IRBTModUtils.Extension;
using System;

namespace CBTBehaviorsEnhanced.Extensions
{
    public static class AbstractActorExtensions
    {


        public static float ApplyChargeDamageReduction(this AbstractActor actor, float rawDamage)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting Charge damage:");
            return AbstractActorExtensions.AdjustDamage(actor, rawDamage, ModStats.ChargeTargetDamageReductionMulti);
        }

        public static float ApplyChargeInstabReduction(this AbstractActor actor, float rawInstab)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting Charge instability:");
            return AbstractActorExtensions.AdjustDamage(actor, rawInstab, ModStats.ChargeTargetInstabReductionMulti);
        }

        public static float ApplyDFADamageReduction(this AbstractActor actor, float rawDamage)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting DFA damage:");
            return AbstractActorExtensions.AdjustDamage(actor, rawDamage, ModStats.DeathFromAboveTargetDamageReductionMulti);
        }

        public static float ApplyDFAInstabReduction(this AbstractActor actor, float rawInstab)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting DFA instability:");
            return AbstractActorExtensions.AdjustDamage(actor, rawInstab, ModStats.DeathFromAboveTargetInstabReductionMulti);
        }

        public static float ApplyKickDamageReduction(this AbstractActor actor, float rawDamage)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting Kick damage:");
            return AbstractActorExtensions.AdjustDamage(actor, rawDamage, ModStats.KickTargetDamageReductionMulti);
        }

        public static float ApplyKickInstabReduction(this AbstractActor actor, float rawInstab)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting Kick instability:");
            return AbstractActorExtensions.AdjustDamage(actor, rawInstab, ModStats.KickTargetInstabReductionMulti);
        }
        public static float ApplyPhysicalWeaponDamageReduction(this AbstractActor actor, float rawDamage)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting PhysicalWeapon damage:");
            return AbstractActorExtensions.AdjustDamage(actor, rawDamage, ModStats.PhysicalWeaponTargetDamageReductionMulti);
        }

        public static float ApplyPhysicalWeaponInstabReduction(this AbstractActor actor, float rawInstab)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting PhysicalWeapon instability:");
            return AbstractActorExtensions.AdjustDamage(actor, rawInstab, ModStats.PhysicalWeaponTargetInstabReductionMulti);
        }

        public static float ApplyPunchDamageReduction(this AbstractActor actor, float rawDamage)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting Punch damage:");
            return AbstractActorExtensions.AdjustDamage(actor, rawDamage, ModStats.PunchTargetDamageReductionMulti);
        }

        public static float ApplyPunchInstabReduction(this AbstractActor actor, float rawInstab)
        {
            Mod.MeleeLog.Debug?.Log($"  Adjusting Punch instability:");
            return AbstractActorExtensions.AdjustDamage(actor, rawInstab, ModStats.PunchTargetInstabReductionMulti);
        }

        private static float AdjustDamage(AbstractActor actor, float rawDamage, string statName)
        {
            // Modifiers
            Statistic reduceMultiStat = actor.StatCollection.GetStatistic(statName);
            if (reduceMultiStat == null || reduceMultiStat.Value<float>() == 1f)
                return rawDamage;

            float adjusted = (float)Math.Floor(rawDamage * reduceMultiStat.Value<float>());
            Mod.MeleeLog.Debug?.Log($" - Target reduction multi: {reduceMultiStat.Value<float>()} " +
                $" x rawDamage: {rawDamage} => adjusted: {adjusted}");
            return adjusted;

        }

        public static float MaxShootingRange(AbstractActor actor)
        {
            float maxRange = 0;
            foreach (Weapon wep in actor.Weapons)
            {
                if (wep.CanFire && wep.MaxRange > maxRange)
                    maxRange = wep.MaxRange;
            }

            return maxRange;
        }

        public static void DumpEvasion(this AbstractActor actor, bool forceUnsteady = true)
        {
            Mod.Log.Debug?.Log($"Dumping {actor.EvasivePipsCurrent} evasion pips on actor: {actor.DistinctId()}");

            actor.EvasivePipsCurrent = 0;
            SharedState.Combat.MessageCenter.PublishMessage(new EvasiveChangedMessage(actor.GUID, actor.EvasivePipsCurrent));

            // If we are a mech, force unsteady
            if (forceUnsteady && actor is Mech mech)
            {
                mech.IsUnsteady = true;
                SharedState.Combat.MessageCenter.PublishMessage(new UnsteadyChangedMessage(actor.GUID));
                Mod.Log.Debug?.Log($"Actor: {actor.DistinctId()} was forced unsteady: {mech.IsUnsteady}");
            }
        }
    }

}
