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
            grant = Equipment.MakeReturn();
            var charge = RechargeFeedback.For(firedItem);
            if (charge.ReadyAt > 0f) grant.pending = charge;
        }

        internal static void Track(HandItem_Shoot_Grapple launcher, Projectile_Grapple shot)
        {
            if (!Equipment.Special(launcher) || shot == null) return;
            shot.GetComponent<ObjectTagger>()?.AddTag("Artifact");
            var tracked = new Flight(launcher, shot);
            flights.Add(shot, tracked);
            TipGlow.Attach(shot, tracked.anchor, tracked.grant);
        }

        // The launcher may be destroyed before either hand grabs the anchor.
        internal static void Grip(ENT_Player.Hand hand)
        {
            var hold = hand?.handhold;
            if (hold == null || !hold.TryGetComponent<Projectile_Grapple>(out var shot) ||
                !flights.TryGetValue(shot, out var f) || !ReferenceEquals(f.anchor, hold) ||
                !shot.HasHitSurface()) return;

            // The range check can set recalling even after impact.
            if (ReferenceEquals(f.firedBy.inventoryHand?.currentItem, f.firedItem)) return;
            flights.Remove(shot);
            f.anchor.allowAirbornJump = true;
            f.anchor.dropOnJump = true;
            if (f.anchor.modules == null) f.anchor.modules = new List<HandholdModule>();
            f.grant.Initialize(hold);
            f.anchor.modules.Add(f.grant);
        }

        internal static void Forget(Projectile_Grapple shot) => flights.Remove(shot);

        internal static void AfterMove(Projectile_Grapple shot)
        {
            if (!flights.TryGetValue(shot, out var flight)) return;
            // An abandoned anchor still needs to play its recharge sound.
            if (flight.firedItem.hasBeenDestroyed) flight.grant.Update();
            else BlinkShot.AfterMove(flight.source, shot);
        }

        // The other hand can lose its grip before the shot latches.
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
            internal RechargeFeedback pending;
            private bool returned;
            internal bool Available => launchLife == life && !returned;

            public override void Update()
            {
                if (pending == null || !Available) return;
                pending.Execute();
                if (pending.ReadyAt == 0f) pending = null;
            }

            public override void OnJump(ENT_Player player, ENT_Player.Hand hand, bool hasJumped = false) =>
                ReturnTo(player, hand, byJump: true, hasJumped: hasJumped);

            internal void ReturnTo(ENT_Player player, ENT_Player.Hand hand, bool byJump, bool hasJumped = false)
            {
                if (!Available) return;
                var previous = hand.inventoryHand?.currentItem;
                base.OnJump(player, hand, hasJumped);
                var current = hand.inventoryHand?.currentItem;
                returned = !ReferenceEquals(previous, current) && Rules.IsOurs(current?.prefabName);
                if (!returned) return;
                BlinkShot.Retrieved((HandItem_Shoot_Grapple)current.GetHandItem(), pending?.ReadyAt ?? 0f);
                // Draining stamina can drop the grip mid-callback.
                Equipment.ChargeRecovery(hand, byJump);
            }
        }
    }
}
