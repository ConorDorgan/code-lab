using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using FootRace.Core;
using Xunit;

public class PickupsTests
{
    private static ShoveBody At(string id, float x, float y, float z) =>
        new ShoveBody { PlayerId = id, Position = new Vector3(x, y, z), Stats = CharacterStats.From(Array.Empty<UpgradeDef>()) };

    // ---------- Shield and other effects ----------

    [Fact]
    public void ShieldTakesOneHitAndCoversYouForAMoment()
    {
        var e = new RunnerEffects();
        e.Shield();
        Assert.False(e.TakeHit());
        e.Tick(1);
        Assert.False(e.TakeHit()); // still covered
        e.Tick(1);
        Assert.True(e.TakeHit());
        e.Shield();
        e.Tick(PickupRules.ShieldTime + 0.1f);
        Assert.True(e.TakeHit());
    }

    [Fact]
    public void HitsThawYouAndPopBalloonsButKeepTheDrink()
    {
        var e = new RunnerEffects();
        e.Freeze(); e.Float(); e.Boost();
        Assert.Equal(PickupRules.BoostSpeed, e.SpeedFactor);
        Assert.True(e.TakeHit());
        Assert.Equal((0, 0), (e.Frozen, e.Floating));
        Assert.True(e.Boosted > 0);
        e.Reset();
        Assert.Equal(1, e.SpeedFactor);
    }

    // ---------- Banana ----------

    [Fact]
    public void BananaTripsOthersAtOnceAndItsOwnerLater()
    {
        var peel = new Banana { OwnerId = "a", DroppedAt = 10 };
        Assert.True(peel.Trips(At("b", 0.5f, 0, 0), 10));
        Assert.False(peel.Trips(At("a", 0, 0, 0), 11));
        Assert.True(peel.Trips(At("a", 0, 0, 0), 11.6));
        Assert.False(peel.Trips(At("b", 1, 0, 0), 20));
        Assert.False(peel.Trips(At("b", 0, 1, 0), 20));
        var jumping = At("b", 0, 0.3f, 0);
        jumping.Grounded = false;
        Assert.False(peel.Trips(jumping, 20));
        var immune = At("b", 0, 0, 0);
        immune.ImmuneUntil = 21;
        Assert.False(peel.Trips(immune, 20));
    }

    [Fact]
    public void SlippingLeavesYouUnableToSteerForAWhile()
    {
        var runner = At("b", 0, 0, 0);
        var hit = PickupRules.Slip(runner, new Vector3(0, 0, 8), 5).Value;
        Assert.Equal(2.8f, hit.Knockback.Z, 3);
        Assert.Equal(PickupRules.SlipDamage, hit.Damage);
        Assert.Equal(6.5, runner.ImmuneUntil);
        var motor = new RunnerMotor(runner.Stats);
        motor.Knockback(hit.Knockback, hit.Stun.Value);
        for (int i = 0; i < 60; i++) motor.Step(new RunnerInput { Grounded = i > 20, Move = Vector2.UnitY }, 1 / 60f);
        Assert.True(motor.IsStunned);
        Assert.Equal(2.8f, motor.Velocity.Z, 3);
        runner = At("b", 0, 0, 0);
        runner.Effects.Shield();
        Assert.Null(PickupRules.Slip(runner, Vector3.UnitZ, 5));
    }

    // ---------- Freeze ray ----------

    [Fact]
    public void FreezeRayPicksWhoeverIsNearestTheMiddle()
    {
        var me = At("a", 0, 0, 0);
        ShoveBody Shoot(params ShoveBody[] others) => PickupRules.Freeze(me, Vector3.UnitZ, others.Append(me), 0);
        var close = At("b", 1.5f, 0, 20);
        var centre = At("c", 0.2f, 0, 30);
        Assert.Same(centre, Shoot(close, centre));
        Assert.Equal(PickupRules.FreezeTime, centre.Effects.Frozen);
        Assert.Equal(0, close.Effects.Frozen);
        Assert.Equal(3.0, centre.ImmuneUntil, 3);
        Assert.Null(Shoot(At("d", 0, 0, 36)));
        Assert.Null(Shoot(At("d", 5, 0, 20)));
        Assert.Null(Shoot(At("d", 0, 0, -3)));
        Assert.NotNull(Shoot(At("d", 0.4f, 0, 1.5f)));
    }

    [Fact]
    public void FreezeRayIsStoppedByShieldsAndSmoke()
    {
        var target = At("b", 0, 0, 20);
        var cloud = new SmokeCloud { Position = new Vector3(0, 0, 10) };
        Assert.Null(PickupRules.Freeze(At("a", 0, 0, 0), Vector3.UnitZ, new[] { target }, 1, (a, b) => !cloud.Hides(a, b, 1)));
        target.Effects.Shield();
        Assert.Same(target, PickupRules.Freeze(At("a", 0, 0, 0), Vector3.UnitZ, new[] { target }, 1));
        Assert.Equal(0, target.Effects.Frozen);
    }

    // ---------- Smoke ----------

    [Fact]
    public void SmokeHidesWhatIsInsideAndBehindIt()
    {
        var cloud = new SmokeCloud { Position = new Vector3(0, 0, 10), MadeAt = 5 };
        bool Hides(float x, float z, double now = 6) => cloud.Hides(new Vector3(0, 1, -10), new Vector3(x, 1, z), now);
        Assert.True(Hides(0, 30));
        Assert.True(Hides(0, 10));
        Assert.False(Hides(0, 0));
        Assert.False(Hides(20, 10));
        Assert.False(Hides(0, 30, 11.5));
    }

    // ---------- Swapper ----------

    [Fact]
    public void SwapsWithTheNextRunnerAhead()
    {
        var me = At("a", 0, 0, 10);
        var next = At("b", 3, 2, 30);
        next.Grounded = false;
        var all = new[] { me, At("c", 0, 0, 60), next, At("d", 0, 0, 5) };
        Assert.Same(next, PickupRules.SwapTarget(me, all, 0));
        Assert.True(PickupRules.Swap(me, next, 0));
        Assert.Equal((30f, 10f), (me.Position.Z, next.Position.Z));
        Assert.True(next.Grounded && !me.Grounded);
        Assert.Null(PickupRules.SwapTarget(me, all, 9)); // mid-air
        Assert.Null(PickupRules.SwapTarget(all[1], all, 9)); // leading
        all[1].Effects.Shield();
        Assert.False(PickupRules.Swap(all[3], all[1], 9));
        Assert.Equal(60, all[1].Position.Z);
    }

    // ---------- Giant fist and air horn ----------

    [Fact]
    public void GiantFistHitsMuchHarderThanAShove()
    {
        var me = At("a", 0, 0, 0);
        var target = At("b", 0, 0, 4);
        var hits = PickupRules.Punch(me, new[] { me, target, At("c", 0, 0, -1), At("d", 0, 0, 5) }, 0);
        Assert.Equal("b", Assert.Single(hits).TargetId);
        Assert.Equal(PickupRules.FistForwards, hits[0].Knockback.Z); // no help up the course
        Assert.True(hits[0].Knockback.Y > 2 * me.Stats.ShoveForce * ShoveRules.UpwardShare);
        var chaser = At("e", 0, 0, -3);
        me.Facing = -Vector3.UnitZ;
        Assert.True(PickupRules.Punch(me, new[] { chaser }, 0).Single().Knockback.Z < -2 * me.Stats.ShoveForce);
        Assert.Equal(0, me.ReadyAt); // the ordinary shove is still ready
        Assert.Empty(PickupRules.Punch(me, new[] { target }, 1)); // immune
    }

    [Fact]
    public void AirHornReachesAllRoundButOnlyLiftsThoseOnTheGround()
    {
        var me = At("a", 0, 0, 0);
        var jumping = At("c", 0, 2, -8);
        jumping.Grounded = false;
        var hits = PickupRules.Honk(me, new[] { me, At("b", 0, 0, 11), jumping, At("d", 13, 0, 0) }, 0);
        Assert.Equal(new[] { "b", "c" }, hits.Select(h => h.TargetId));
        Assert.True(hits[0].Knockback.Y > 0 && hits[0].Stun > 0);
        Assert.True(hits[1].Knockback == Vector3.Zero && hits[1].Stun == null);
    }

    // ---------- First aid kit and balloons ----------

    [Fact]
    public void FirstAidKitIsKeptAtFullHealth()
    {
        var h = new Health();
        Assert.False(PickupRules.Heal(h));
        h.Hurt(75);
        Assert.True(PickupRules.Heal(h));
        Assert.Equal(85, h.Current);
        h.Hurt(100);
        Assert.False(PickupRules.Heal(h));
    }

    [Fact]
    public void BalloonsStopALongFall()
    {
        var motor = new RunnerMotor(CharacterStats.From(Array.Empty<UpgradeDef>()));
        motor.SetVelocity(new Vector3(0, -20, 0));
        float height = 0, lowest = 0;
        for (int i = 0; i < PickupRules.FloatTime * 60; i++)
        {
            motor.SetVelocity(new Vector3(motor.Velocity.X, PickupRules.Lift(motor.Velocity.Y, 1 / 60f), motor.Velocity.Z));
            height += motor.Step(new RunnerInput(), 1 / 60f).Y;
            lowest = Math.Min(lowest, height);
        }
        Assert.InRange(lowest, -7, -3);
        Assert.InRange(height, 0, 4);
    }

    // ---------- Boxes ----------

    [Fact]
    public void BoxesGiveStrongerThingsFurtherBack()
    {
        Dictionary<string, int> Count(int place, float health)
        {
            var rng = new Rng(5);
            return Enumerable.Range(0, 5000).Select(_ => ItemBox.Roll(rng, place, 8, health)).GroupBy(i => i.Id).ToDictionary(g => g.Key, g => g.Count());
        }
        var first = Count(1, 50);
        var last = Count(8, 50);
        Assert.False(first.ContainsKey("swap")); // nobody ahead
        Assert.True(last["swap"] > 300);
        Assert.True(last["energy_drink"] > first["energy_drink"] * 3 / 2 && last["giant_fist"] > first["giant_fist"]);
        Assert.True(first["banana"] > last["banana"] * 2);
        Assert.Equal(ItemCatalog.All.Count, last.Count);
        Assert.False(Count(8, 100).ContainsKey("first_aid_kit"));
        ItemBox.Roll(new Rng(1), 1, 1, 100); // running alone
    }

    [Fact]
    public void NewItemsNeedNoWeights() =>
        Assert.Equal("x", ItemBox.Roll(new Rng(1), 3, 8, 100, new[] { new ItemDef("x", "X", "") }).Id);

    /// <summary>editor/test.mjs checks the same rolls.</summary>
    [Fact]
    public void RollsMatchTheEditorsCopy()
    {
        var rng = new Rng(42);
        Assert.Equal("smoke_bomb banana swap energy_drink banana balloons swap smoke_bomb", string.Join(" ", Enumerable.Range(1, 8).Select(place => ItemBox.Roll(rng, place, 8, 50, ItemCatalog.All.Where(i => Mine.Contains(i.Id)).ToList()).Id)));
    }

    private static readonly string[] Mine = { "banana", "freeze_ray", "swap", "energy_drink", "giant_fist", "first_aid_kit", "shield_bubble", "smoke_bomb", "balloons", "air_horn" };

    [Fact]
    public void BigPocketsCarryMore()
    {
        ItemDef A = ItemCatalog.All[0], B = ItemCatalog.All[1], C = ItemCatalog.All[2];
        var one = new HeldItems();
        one.Give(A, 1); one.Give(B, 1);
        Assert.Equal(new[] { B }, one.All);
        var two = new HeldItems();
        two.Give(A, 2); two.Give(B, 2);
        Assert.Same(A, two.InHand);
        two.Switch();
        Assert.Same(B, two.InHand);
        two.Give(C, 2);
        Assert.Equal(new[] { C, A }, two.All);
        two.Remove();
        Assert.Same(A, two.InHand);
        two.Remove(); two.Remove();
        Assert.Null(two.InHand);
    }
}
