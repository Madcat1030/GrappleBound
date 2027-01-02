using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace GrappleBound
{
    internal sealed class BlinkShot
    {
        private const float MomentumFraction = .20f;
        // ENT_Player.AddForce divides by 10 and Movement scales by 175.
        private const float SpeedPerForce = 175f / 10f;
        private static readonly System.Reflection.FieldInfo Velocity = Members.Field(typeof(Projectile), "velocity");
        private const float RetrievalTime = 1f;
        internal const int LockTime = 5, RechargeTime = 15;
        private static readonly Color Cyan = new Color(.06f, .72f, .78f);
        private static readonly Color Green = new Color(.03f, 1f, .48f);
        private static ConditionalWeakTable<HandItem_Shoot_Grapple, BlinkShot> uses =
            new ConditionalWeakTable<HandItem_Shoot_Grapple, BlinkShot>();

        private enum Mode { Grapple, Flying, Blink, Recall, Unhook, Cancelled }
        private Mode mode;
        private CL_Handhold previous;
        private Projectile_Grapple head;
        private Vector3 origin, endpoint, velocity;
        private RaycastHit impact;
        private RechargeFeedback charge;
        private OfflineArt art;
        private (Color inRange, Color outRange)? normalLamp;

        internal static void Reset() => uses = new ConditionalWeakTable<HandItem_Shoot_Grapple, BlinkShot>();

        private static BlinkShot State(HandItem_Shoot_Grapple gun) =>
            uses.GetValue(gun, g => new BlinkShot {
                charge = Equipment.Special(g) ? RechargeFeedback.For(g.item) : null,
                art = g.GetComponent<OfflineArt>()
            });

        internal static void Retrieved(HandItem_Shoot_Grapple gun, float blinkReadyAt)
        {
            var use = State(gun);
            float now = CL_GameManager.gMan.GetGameTime();
            use.charge.SetDeadlines(now + RetrievalTime, blinkReadyAt);
            use.UpdateVisuals(gun, now, Infusion.Active(gun.hand.GetPlayer()));
        }

        internal static bool Begin(HandItem_Shoot_Grapple gun)
        {
            var previous = Flight.HeldAnchor(gun.hand.GetOtherHand());
            if (!Equipment.Special(gun) && previous == null && !uses.TryGetValue(gun, out _)) return true;
            var use = State(gun);
            float now = CL_GameManager.gMan.GetGameTime();
            if (use.charge != null && now < use.charge.OnlineAt) return false;
            use.previous = previous;
            use.head = null;
            bool canBlink = use.charge != null && now >= use.charge.ReadyAt && Infusion.Active(gun.hand.GetPlayer());
            use.mode = canBlink ? Mode.Flying : Mode.Grapple;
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
                !ReferenceEquals(use.head, shot) || gun.recalling || CL_GameManager.gMan.isPaused) return;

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
            // Impact can occur between the Drop input and the launcher's next tick.
            use.mode = use.head.HasHitSurface() ? Mode.Unhook : Mode.Recall;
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
            !uses.TryGetValue(gun, out var use) || (use.mode != Mode.Cancelled &&
                (use.charge == null || CL_GameManager.gMan.GetGameTime() >= use.charge.OnlineAt));

        // Leave the native range raycast and the lamp's smoothing in place.
        private void UpdateVisuals(HandItem_Shoot_Grapple gun, float now, bool infused)
        {
            bool locked = now < charge.OnlineAt;
            if (art != null) art.enabled = locked;
            if (!locked && !infused)
            {
                if (normalLamp.HasValue)
                {
                    (gun.inRangeColor, gun.outRangeColor) = normalLamp.Value;
                    normalLamp = null;
                }
                return;
            }

            normalLamp ??= (gun.inRangeColor, gun.outRangeColor);
            if (locked)
            {
                gun.inRangeColor = gun.outRangeColor = Color.red;
                return;
            }
            bool flash = now >= charge.ReadyAt && now % .65f < .19f;
            gun.inRangeColor = flash ? Green : Cyan;
            gun.outRangeColor = flash ? Green : Color.black;
        }

        internal static bool Tick(HandItem_Shoot_Grapple gun, ref Projectile_Grapple shot, ref bool hasHit)
        {
            if (!Equipment.Special(gun)) return true;
            var player = gun.hand.GetPlayer();
            var use = State(gun);
            var game = CL_GameManager.gMan;
            if (game.isPaused) return false;
            float now = game.GetGameTime();
            bool infused = Infusion.Active(player);
            use.UpdateVisuals(gun, now, infused);
            if (!infused || shot == null || !ReferenceEquals(use.head, shot)) return true;
            if (use.mode == Mode.Recall || use.mode == Mode.Unhook)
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
                use.charge.SetDeadlines(now + LockTime, now + RechargeTime);
                use.UpdateVisuals(gun, now, infused);
                BlinkFlash.Play();
                RechargeFeedback.Blink(player.transform);
            }
            else if (valid) RechargeFeedback.ReadySound(gun.tetherPosition ?? gun.transform);
            use.Rewind(gun, ref shot, ref hasHit);
            return true;
        }

        private void Rewind(HandItem_Shoot_Grapple gun, ref Projectile_Grapple shot, ref bool hasHit)
        {
            Catch(gun, shot);
            shot = null;
            hasHit = false;
        }

        private void Catch(HandItem_Shoot_Grapple gun, Projectile_Grapple shot)
        {
            bool unhook = mode == Mode.Unhook || (mode == Mode.Grapple && shot.HasHitSurface());
            shot._OnProjectileHit -= CaptureImpact;
            Flight.Forget(shot);
            shot.enabled = false;
            UnityEngine.Object.Destroy(shot.gameObject);
            head = null;
            gun.recalling = false;
            mode = Mode.Grapple;
            previous = null;
            gun.anim.SetBool("Grappling", false);
            gun.Recharge();
            if (unhook && charge != null) Retrieved(gun, charge.ReadyAt);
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
