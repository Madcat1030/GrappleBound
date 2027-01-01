using System.Globalization;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace GrappleBound
{
    // The launcher owns the current shot. The item keeps its recharge deadline.
    internal sealed class BlinkShot
    {
        private const float MomentumFraction = .20f;
        // ENT_Player.AddForce divides by 10 and Movement scales by 175.
        private const float SpeedPerForce = 175f / 10f;
        private static readonly System.Reflection.FieldInfo Velocity = Members.Field(typeof(Projectile), "velocity");
        private const string ChargeKey = "mksDeltaReady";
        internal const int LockTime = 5, RechargeTime = 15;
        private static readonly Color Cyan = new Color(.06f, .72f, .78f);
        private static readonly Color Green = new Color(.03f, 1f, .48f);
        private static ConditionalWeakTable<HandItem_Shoot_Grapple, BlinkShot> uses =
            new ConditionalWeakTable<HandItem_Shoot_Grapple, BlinkShot>();

        private enum Mode { Grapple, Flying, Blink, Cancelled }
        internal enum Phase { Locked, GrappleOnly, Ready }
        private Mode mode;
        private CL_Handhold previous;
        private Projectile_Grapple head;
        private Vector3 origin, endpoint, velocity;
        private RaycastHit impact;
        private float readyAt;
        private OfflineArt art;
        private bool recall;

        internal static void Reset() => uses = new ConditionalWeakTable<HandItem_Shoot_Grapple, BlinkShot>();

        internal static float ReadCharge(Item item)
        {
            if (!Rules.IsOurs(item.prefabName)) return 0f;
            float.TryParse(item.GetFirstDataStringByType(ChargeKey).ToString(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out float deadline);
            return deadline;
        }

        internal static void StoreCharge(Item item, float deadline)
        {
            item.SetFirstDataStringsofType(ChargeKey, deadline.ToString("R", CultureInfo.InvariantCulture));
            foreach (var module in item.executionModules)
                if (module is RechargeFeedback feedback) feedback.Schedule(deadline);
        }

        internal static Phase PhaseAt(float readyAt, float now)
        {
            if (now >= readyAt) return Phase.Ready;
            return readyAt - now > RechargeTime - LockTime ? Phase.Locked : Phase.GrappleOnly;
        }

        private static BlinkShot State(HandItem_Shoot_Grapple gun) =>
            uses.GetValue(gun, g => new BlinkShot {
                readyAt = ReadCharge(g.item), art = g.GetComponent<OfflineArt>()
            });

        internal static bool Begin(HandItem_Shoot_Grapple gun)
        {
            var previous = Flight.HeldAnchor(gun.hand.GetOtherHand());
            bool infused = Equipment.Special(gun) && Infusion.Active(gun.hand.GetPlayer());
            if (!infused && previous == null && !uses.TryGetValue(gun, out _)) return true;
            var use = State(gun);
            var phase = infused ? PhaseAt(use.readyAt, CL_GameManager.gMan.GetGameTime()) : Phase.GrappleOnly;
            if (phase == Phase.Locked) return false;
            use.previous = previous;
            use.head = null;
            use.recall = false;
            use.mode = phase == Phase.Ready ? Mode.Flying : Mode.Grapple;
            return true;
        }

        internal static void Launched(HandItem_Shoot_Grapple gun, Projectile_Grapple shot)
        {
            if (!uses.TryGetValue(gun, out var use)) return;
            use.head = shot;
            if (use.mode != Mode.Flying) return;
            use.origin = shot.transform.position;
            use.velocity = Vector3.zero;
            use.impact = default;
            shot._OnProjectileHit += use.CaptureImpact;
        }

        // The native hit callback runs just before the piton sticks and loses its velocity.
        private void CaptureImpact(Projectile shot, RaycastHit hit, ObjectTagger tagger)
        {
            if (!ReferenceEquals(head, shot)) return;
            velocity = (Vector3)Velocity.GetValue(shot);
            impact = hit.distance > 0f ? hit : default;
        }

        // Decide once, immediately after projectile physics. The launcher can update
        // a frame later, by which time the player may have changed their grip.
        internal static void AfterMove(HandItem_Shoot_Grapple gun, Projectile_Grapple shot)
        {
            if (gun == null || !uses.TryGetValue(gun, out var use) || use.mode != Mode.Flying ||
                !ReferenceEquals(use.head, shot) || use.recall || gun.recalling || CL_GameManager.gMan.isPaused) return;

            bool wall = shot.HasHitSurface();
            var offset = shot.transform.position - use.origin;
            float range = gun.GetGrappleReach();
            if (!wall && offset.sqrMagnitude < range * range) return;

            shot._OnProjectileHit -= use.CaptureImpact;
            if (InputManager.GetButton(gun.hand.fireButton).Pressed)
            {
                use.mode = Mode.Grapple;
                return;
            }
            use.mode = Mode.Blink;
            if (!wall)
            {
                // A pierced prop can fire the hit callback without stopping the shot.
                use.impact = default;
                use.velocity = (Vector3)Velocity.GetValue(shot);
            }
            else if (use.impact.distance > 0f)
                offset = use.impact.point - use.origin;
            use.endpoint = use.origin + Vector3.ClampMagnitude(offset, range);
        }

        internal static CL_Handhold TakeAnchor(HandItem_Shoot_Grapple gun, Projectile_Grapple shot)
        {
            if (!uses.TryGetValue(gun, out var use) || !ReferenceEquals(use.head, shot)) return null;
            var anchor = use.previous;
            use.previous = null;
            return anchor;
        }

        internal static bool Recall(HandItem_Shoot_Grapple gun)
        {
            if (!uses.TryGetValue(gun, out var use) || use.head == null ||
                !Infusion.Active(gun.hand.GetPlayer())) return false;
            use.recall = true;
            return true;
        }

        // The other launcher may already have updated this frame, or may have
        // its own blink queued. Clear its real tether before moving the player.
        private static readonly System.Reflection.FieldInfo Tether = Members.Field(typeof(HandItem_Shoot_Grapple), "grappleProjectile");
        private static readonly System.Reflection.FieldInfo Latched = Members.Field(typeof(HandItem_Shoot_Grapple), "hasHit");

        private static void ReturnOther(ENT_Player.Hand other)
        {
            if (!(other?.inventoryHand.currentItem?.GetHandItem() is HandItem_Shoot_Grapple gun) || gun == null) return;
            var shot = (Projectile_Grapple)Tether.GetValue(gun);
            if (shot != null)
            {
                Tether.SetValue(gun, null);
                Latched.SetValue(gun, false);
                State(gun).Catch(gun, shot);
                gun.used = false;
            }
            else if (gun.used && uses.TryGetValue(gun, out var pending) && ReferenceEquals(pending.head, null))
            {
                // StartShoot spent the ammo, but the animation hasn't called Shoot yet.
                pending.mode = Mode.Cancelled;
                pending.previous = null;
                gun.Recharge();
                gun.used = false;
            }
        }

        internal static bool CanDispatch(HandItem_Shoot_Grapple gun) =>
            !uses.TryGetValue(gun, out var use) || use.mode != Mode.Cancelled;

        // Leave the native range raycast and the lamp's smoothing in place.
        private void UpdateVisuals(HandItem_Shoot_Grapple gun, float now)
        {
            var phase = PhaseAt(readyAt, now);
            if (art != null) art.enabled = phase == Phase.Locked;
            if (phase == Phase.Locked)
            {
                gun.inRangeColor = gun.outRangeColor = Color.red;
                return;
            }
            bool flash = phase == Phase.Ready && now % .65f < .19f;
            gun.inRangeColor = flash ? Green : Cyan;
            gun.outRangeColor = flash ? Green : Color.black;
        }

        internal static bool Tick(HandItem_Shoot_Grapple gun, ref Projectile_Grapple shot, ref bool hasHit)
        {
            if (!Equipment.Special(gun)) return true;
            var player = gun.hand.GetPlayer();
            if (!Infusion.Active(player))
            {
                if (uses.TryGetValue(gun, out var previous) && previous.art != null && previous.art.enabled)
                {
                    previous.art.enabled = false;
                    gun.inRangeColor = Cyan;
                    gun.outRangeColor = Color.red;
                }
                return true;
            }
            var use = State(gun);
            var game = CL_GameManager.gMan;
            if (game.isPaused) return false;
            float now = game.GetGameTime();
            use.UpdateVisuals(gun, now);
            if (shot == null || !ReferenceEquals(use.head, shot)) return true;
            if (use.recall)
            {
                use.Rewind(gun, ref shot, ref hasHit);
                return true;
            }
            if (use.mode != Mode.Blink || gun.recalling) return true;

            bool valid = !player.dead && !game.IsReviving() && ReferenceEquals(gun.hand.inventoryHand.currentItem, gun.item);
            if (valid && BlinkTarget.TryFind(player, use.endpoint, use.impact, shot.hitMask.value, out var target, out var normal))
            {
                var drift = use.velocity;
                if (Vector3.Dot(drift, normal) < 0f) drift = Vector3.ProjectOnPlane(drift, normal);
                var other = gun.hand.GetOtherHand();
                ReturnOther(other);
                Flight.Recover(other, gun, shot);
                player.Teleport(target, player.transform.rotation);
                player.AddForce(drift * (MomentumFraction / SpeedPerForce));
                player.AddNewBuff(new BuffContainer {
                    id = "mks_BlinkFloat", buffTime = 1f, loseRate = .5f, loseRateEffectedByPerks = false,
                    buffs = new System.Collections.Generic.List<BuffContainer.Buff> {
                        new BuffContainer.Buff { id = "addGravity", maxAmount = -.8f }
                    }
                });
                use.readyAt = now + RechargeTime;
                StoreCharge(gun.item, use.readyAt);
                use.UpdateVisuals(gun, now);
                BlinkFlash.Play();
            }
            else if (valid) RechargeFeedback.ReadySound(gun.tetherPosition ?? gun.transform);
            use.Rewind(gun, ref shot, ref hasHit);
            return true;
        }

        // The native return flight can't move a projectile after HasHitSurface.
        // Complete the same catch in place for either a live or a latched tether.
        private void Rewind(HandItem_Shoot_Grapple gun, ref Projectile_Grapple shot, ref bool hasHit)
        {
            Catch(gun, shot);
            shot = null;
            hasHit = false;
        }

        private void Catch(HandItem_Shoot_Grapple gun, Projectile_Grapple shot)
        {
            shot._OnProjectileHit -= CaptureImpact;
            Flight.Forget(shot);
            shot.enabled = false;
            UnityEngine.Object.Destroy(shot.gameObject);
            head = null;
            gun.recalling = recall = false;
            mode = Mode.Grapple;
            previous = null;
            gun.anim.SetBool("Grappling", false);
            gun.Recharge();
        }
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), nameof(HandItem_Shoot_Grapple.Shoot))]
    internal static class Dispatch
    {
        internal static bool Prefix(HandItem_Shoot_Grapple __instance) => BlinkShot.CanDispatch(__instance);
    }

    [HarmonyPatch(typeof(HandItem_Shoot_Grapple), nameof(HandItem_Shoot_Grapple.StartShoot))]
    internal static class Trigger
    {
        internal static bool Prefix(HandItem_Shoot_Grapple __instance, Projectile_Grapple ___grappleProjectile) =>
            ___grappleProjectile != null || __instance.used || BlinkShot.Begin(__instance);
    }

    [HarmonyPatch(typeof(Inventory), nameof(Inventory.DropItemFromHand))]
    internal static class RecallPiton
    {
        internal static bool Prefix(Inventory __instance, int h, bool addtoInventory, bool force, bool pocket)
        {
            if (addtoInventory || force || pocket || Inventory.IsShowingInventory()) return true;
            var hand = __instance.itemHands[h];
            if (!(hand.currentItem?.GetHandItem() is HandItem_Shoot_Grapple gun) || !Equipment.Special(gun) ||
                !InputManager.GetButton(hand.hand.throwButton).Down) return true;
            return !BlinkShot.Recall(gun);
        }
    }
}
