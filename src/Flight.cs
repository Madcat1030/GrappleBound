using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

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
            flights = new ConditionalWeakTable<Projectile_Grapple, Flight>();
        }

        private readonly Vector3 origin;
        private readonly float distance;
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
            origin = shot.transform.position;
            distance = Preview(launcher.maxProjectileRange + firedBy.GetPlayer().curBuffs.GetBuff(launcher.rangeBuff), launcher);
            // Start the Auto Piton delay with the wall object's lifetime. Keep the
            // module detached until someone actually grips the stuck piton.
            grant = Equipment.MakeReturn();
            if (anchor != null) grant.Initialize(anchor);
        }

        internal static void Track(HandItem_Shoot_Grapple launcher, Projectile_Grapple shot)
        {
            if (!Equipment.Special(launcher) || shot == null) return;
            var tracked = new Flight(launcher, shot);
            flights.Add(shot, tracked);
            TipGlow.Attach(shot, tracked.anchor, tracked.grant);
        }

        // Input to this method is the vanilla maxProjectileRange + rangeBuff.
        internal static float Preview(float raw, HandItem_Shoot_Grapple launcher)
        {
            if (!Equipment.Special(launcher)) return raw;
            var player = launcher.hand.GetPlayer();
            return Rules.Shot(raw, 0f, player.GetInteractDistance(launcher.hand.id),
                player.GetBaseInteractDistance());
        }

        internal static float ShotLimit(float raw, Projectile_Grapple shot)
        {
            if (ReferenceEquals(shot, null) || !flights.TryGetValue(shot, out var f)) return raw;
            // A moving wall or changing reach must not recall a successful latch.
            return shot.HasHitSurface() ? float.PositiveInfinity : f.distance;
        }

        internal static float TetherLimit(float raw, Projectile_Grapple shot)
        {
            if (ReferenceEquals(shot, null) || !flights.TryGetValue(shot, out var f)) return raw;
            // The 2x/3x safety limits must not cut off a buffed shot or consume a
            // missed shot merely because an arm debuff made its range very small.
            return Math.Max(raw, f.distance);
        }

        internal static float ClipSweep(float step, Projectile projectile)
        {
            if (!(projectile is Projectile_Grapple shot) || !flights.TryGetValue(shot, out var f) ||
                projectile.hitMask.value == 0 || step <= 0f) return step;
            var offset = projectile.lastPos - f.origin;
            var unit = (projectile.transform.position - projectile.lastPos) / step;
            // Account for the sphere radius as well as its centre. Leave the
            // projectile position alone so a miss follows the built-in recall path.
            return Rules.LimitStep(step, offset.sqrMagnitude, Vector3.Dot(offset, unit),
                Math.Max(0f, f.distance - projectile.hitRadius));
        }

        // Both an automatic reel and a later manual grab go through Hand.GrabHold.
        // A released launcher may already have been destroyed by Unity. The wall
        // projectile carries the identity, even if the other hand picks it up.
        internal static void Grip(ENT_Player.Hand hand)
        {
            var hold = hand?.handhold;
            if (hold == null || !hold.TryGetComponent<Projectile_Grapple>(out var shot) ||
                !flights.TryGetValue(shot, out var f) || !ReferenceEquals(f.anchor, hold) ||
                !shot.HasHitSurface() || (f.source != null && f.source.recalling)) return;

            // Native RemoveItem clears the firing slot before the automatic grab.
            // A manual grip cannot redeem a tether that's still in the original hand.
            if (ReferenceEquals(f.firedBy.inventoryHand?.currentItem, f.firedItem)) return;
            flights.Remove(shot);
            // Permit the ordinary airborne jump callback even on a prefab
            // that normally disallows jumping away from this type of grip.
            f.anchor.allowAirbornJump = true;
            f.anchor.dropOnJump = true;
            if (f.anchor.modules == null) f.anchor.modules = new List<HandholdModule>();
            f.anchor.modules.Add(f.grant);
        }

        // This is called immediately before a latched grapple releases the opposite grip.
        // Only physically gripped bound anchors have a ReturnModule. Do not jump the player,
        // call arbitrary handhold effects, or require the outgoing shot to be special.
        internal static void OnGrapplePull(ENT_Player.Hand other, HandItem_Shoot_Grapple launcher, Projectile_Grapple shot)
        {
            var anchor = other?.handhold;
            if (anchor == null || anchor.modules == null || launcher.recalling || shot == null ||
                !shot.HasHitSurface() || launcher.hand == null || other.id == launcher.hand.id ||
                (other.interactState != ENT_Player.InteractType.hanging && other.interactState != ENT_Player.InteractType.hold) ||
                !ReferenceEquals(other.GetPlayer(), launcher.hand.GetPlayer()) ||
                ReferenceEquals(shot.GetComponent<CL_Handhold>(), anchor)) return;

            foreach (var module in anchor.modules)
            {
                if (!(module is ReturnModule recovery) || !recovery.enabled) continue;
                recovery.OnJump(other.GetPlayer(), other);
                break;
            }
        }

        // Observe the native one-use return without replacing its timing or stamina checks.
        internal sealed class ReturnModule : HandholdModule_GrantItemOnRelease
        {
            private readonly uint launchLife = life;
            private bool returned;
            internal bool Available => launchLife == life && !returned;

            public override void OnJump(ENT_Player player, ENT_Player.Hand hand, bool hasJumped = false)
            {
                if (launchLife != life) return;
                var previous = hand.inventoryHand?.currentItem;
                base.OnJump(player, hand, hasJumped);
                // The native handhold is destroyed next frame. Hide its light immediately.
                var current = hand.inventoryHand?.currentItem;
                returned |= !ReferenceEquals(previous, current) && Rules.IsOurs(current?.prefabName);
            }
        }
    }
}
