using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace GrappleBound
{
    internal sealed class Flight
    {
        private static ConditionalWeakTable<Projectile_Grapple, Flight> flights =
            new ConditionalWeakTable<Projectile_Grapple, Flight>();

        private static uint life;
        internal static void EndPreviousLife()
        {
            // A late arrival or Jump on an old anchor cannot pay out after a revive.
            life++;
            BlinkShot.Reset();
            flights = new ConditionalWeakTable<Projectile_Grapple, Flight>();
        }

        private readonly CL_Handhold anchor;
        private readonly ReturnModule grant;
        private readonly ENT_Player.Hand firedBy;
        private readonly HandItem_Shoot_Grapple source;
        private readonly Item firedItem;

        private Flight(HandItem_Shoot_Grapple launcher, Projectile_Grapple shot)
        {
            firedBy = launcher.hand;
            source = launcher;
            firedItem = launcher.item;
            anchor = shot.GetComponent<CL_Handhold>();
            // Keep the module detached until someone grips the stuck piton.
            grant = Equipment.MakeReturn();
            grant.readyAt = BlinkShot.ReadCharge(firedItem);
        }

        internal static void Track(HandItem_Shoot_Grapple launcher, Projectile_Grapple shot)
        {
            if (!Equipment.Special(launcher) || shot == null) return;
            shot.GetComponent<ObjectTagger>()?.AddTag("Artifact");
            var tracked = new Flight(launcher, shot);
            flights.Add(shot, tracked);
            TipGlow.Attach(shot, tracked.anchor, tracked.grant);
        }

        // Both an automatic reel and a later manual grab go through Hand.GrabHold.
        // A released launcher may already have been destroyed by Unity. The wall
        // projectile carries the identity, even if the other hand picks it up.
        internal static void Grip(ENT_Player.Hand hand)
        {
            var hold = hand?.handhold;
            if (hold == null || !hold.TryGetComponent<Projectile_Grapple>(out var shot) ||
                !flights.TryGetValue(shot, out var f) || !ReferenceEquals(f.anchor, hold) ||
                !shot.HasHitSurface()) return;

            // The range check can set recalling even after impact. A real miss
            // never sticks, and RemoveItem clears the launcher before GrabHold.
            if (ReferenceEquals(f.firedBy.inventoryHand?.currentItem, f.firedItem)) return;
            flights.Remove(shot);
            // Permit the ordinary airborne jump callback even on a prefab
            // that normally disallows jumping away from this type of grip.
            f.anchor.allowAirbornJump = true;
            f.anchor.dropOnJump = true;
            if (f.anchor.modules == null) f.anchor.modules = new List<HandholdModule>();
            // An old, abandoned anchor may already have finished recharging.
            if (f.grant.readyAt > 0f && f.grant.readyAt <= CL_GameManager.gMan.GetGameTime())
                f.grant.readyAt = 0f;
            f.grant.Initialize(hold);
            f.anchor.modules.Add(f.grant);
        }

        internal static void Forget(Projectile_Grapple shot) => flights.Remove(shot);

        internal static HandItem_Shoot_Grapple Launcher(Projectile_Grapple shot) =>
            flights.TryGetValue(shot, out var flight) ? flight.source : null;

        // Sample the other hand at trigger press. Stamina loss or releasing fire
        // can clear the grip before the native latch coroutine runs next frame.
        internal static CL_Handhold HeldAnchor(ENT_Player.Hand hand)
        {
            if (hand == null || (hand.interactState != ENT_Player.InteractType.hanging &&
                hand.interactState != ENT_Player.InteractType.hold)) return null;
            var hold = hand.handhold;
            return hold != null && hold.modules != null &&
                hold.modules.Exists(m => m is ReturnModule r && r.enabled && r.Available) ? hold : null;
        }

        internal static void OnGrapplePull(ENT_Player.Hand other, HandItem_Shoot_Grapple launcher, Projectile_Grapple shot)
        {
            // This runs at the game's forced DropHand, after it committed to a pull.
            if (shot == null || !shot.HasHitSurface()) return;
            Recover(other, launcher, shot);
        }

        internal static void Recover(ENT_Player.Hand other, HandItem_Shoot_Grapple launcher, Projectile_Grapple shot)
        {
            if (other == null || launcher.hand == null || other.id == launcher.hand.id ||
                !ReferenceEquals(other.GetPlayer(), launcher.hand.GetPlayer())) return;
            var previous = BlinkShot.TakeAnchor(launcher, shot);
            if (other.inventoryHand.currentItem != null) return;
            var anchor = HeldAnchor(other);
            if (anchor == null && other.handhold == null && other.interactState == ENT_Player.InteractType.none &&
                previous != null && !previous.GetInUse()) anchor = previous;
            if (anchor == null || ReferenceEquals(shot.GetComponent<CL_Handhold>(), anchor)) return;
            foreach (var module in anchor.modules)
            {
                if (!(module is ReturnModule recovery) || !recovery.enabled || !recovery.Available) continue;
                recovery.ReturnTo(other.GetPlayer(), other, byJump: false);
                break;
            }
        }

        internal sealed class ReturnModule : HandholdModule_GrantItemOnRelease
        {
            private readonly uint launchLife = life;
            internal float readyAt;
            private bool returned;
            internal bool Available => launchLife == life && !returned;

            // On arrival the game replaces the launcher with a handhold. Finish
            // its pending cue here if the player is still gripping that piton.
            public override void Update()
            {
                if (readyAt <= 0f || !Available) return;
                var game = CL_GameManager.gMan;
                if (game.isPaused || game.GetGameTime() < readyAt) return;
                readyAt = 0f;
                var player = ENT_Player.playerObject;
                if (!Infusion.Active(player) || player.dead || game.IsReviving()) return;
                foreach (var hand in player.hands)
                {
                    if (HeldAnchor(hand)?.modules.Contains(this) != true) continue;
                    RechargeFeedback.Play(hand.handModel, true);
                    break;
                }
            }

            public override void OnJump(ENT_Player player, ENT_Player.Hand hand, bool hasJumped = false) =>
                ReturnTo(player, hand, byJump: true, hasJumped: hasJumped);

            internal void ReturnTo(ENT_Player player, ENT_Player.Hand hand, bool byJump, bool hasJumped = false)
            {
                if (!Available) return;
                var previous = hand.inventoryHand?.currentItem;
                base.OnJump(player, hand, hasJumped);
                // The native handhold is destroyed next frame. Hide its light immediately.
                var current = hand.inventoryHand?.currentItem;
                returned = !ReferenceEquals(previous, current) && Rules.IsOurs(current?.prefabName);
                if (!returned) return;
                // DamageGripStrength can drop an exhausted hand mid-callback.
                // Jump still reads its handhold after OnJump, then releases it.
                Equipment.ChargeRecovery(hand, byJump);
                if (!Infusion.Active(player)) return;
                Infusion.SetVariant(current, true);
                if (readyAt > 0f) BlinkShot.StoreCharge(current, readyAt);
            }
        }
    }
}
