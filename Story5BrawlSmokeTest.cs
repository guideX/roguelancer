#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using NMatrix = System.Numerics.Matrix4x4;
using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace Roguelancer;

/// <summary>
/// Scripted players for the smoke suite and the graphical walkthrough. They
/// press the same buttons a person has; they are not part of the game.
/// </summary>
internal static class StoryFightDriver
{
    /// <param name="Ahead">1 steps toward the opponent, -1 away, 0 stands.</param>
    public readonly record struct Command(int Ahead, MeleeInput Input);

    /// <summary>Blocks punches, steps back from kicks, answers with punches and kicks a staggered opponent.</summary>
    public static Command Careful(MeleeEncounter fight)
    {
        MeleeFighter me = fight.Player, him = fight.Opponent;
        float distance = me.DistanceTo(him);
        if (him.State is MeleeState.Windup or MeleeState.Active) return him.Attack!.BreaksGuard ? new(-1, default) : new(0, new MeleeInput(false, false, true));
        if (him.IsDown) return new(distance < 1.4f ? -1 : 0, default);
        if (distance > 1.12f) return new(1, default);
        if (!me.CanAct) return default;
        return new(0, him.State == MeleeState.Staggered ? new MeleeInput(false, true, false) : new MeleeInput(true, false, false));
    }

    /// <summary>Walks in and only punches.</summary>
    public static Command Reckless(MeleeEncounter fight) => new(fight.Player.DistanceTo(fight.Opponent) > 1.12f ? 1 : 0, new MeleeInput(true, false, false));

    /// <summary>Stands there.</summary>
    public static Command Passive(MeleeEncounter fight) => default;
}

/// <summary>
/// STORY5 ("Dray's Toll") headless coverage: strike timing, direction and
/// distance, single damage per strike, guard, stagger, knockdown and recovery,
/// animation actions and retargeting, the opponent, complete won and lost
/// fights in the real facility, defeat recovery, story outcome, persistence and
/// existing behaviour. No graphics device is used.
/// </summary>
internal sealed class Story5BrawlSmokeTest
{
    private const string Tag = "[STORY5 SMOKE]";
    private const string Dray = StoryBrawlIds.DrayNpcId;
    private const float Dt = 1.0f / 60.0f;

    /// <summary>What the STORY4 build (9cd7ead) writes when "Everything Has a Price" is complete with the shim.</summary>
    private const string Story4CompletedSave = """
        {
          "schema_version": 1,
          "campaign_id": "story.campaign.adam",
          "objective_id": "story2.objective.settling_in",
          "objective_step": "Completed",
          "completed_objectives": [ "story2.objective.settling_in", "story3.objective.whispers_of_escape", "story4.objective.everything_has_a_price" ],
          "flags": [ "story2.flag.locker_a3_released", "story3.flag.escape_talk_accepted", "story3.flag.reyes_round_watched", "story3.knowledge.reyes_arch_pause", "story4.knowledge.gate_guard_answers_trouble", "story4.trade.kell_shim" ],
          "granted_rewards": [ "story2.reward.locker_a3_effects", "story4.grant.bunk_blanket", "story4.grant.mess_ration", "story4.grant.kell_shim" ],
          "possessions": [
            { "item_id": "story.item.adam.holo_photo", "location": "story.storage.locker_a3" },
            { "item_id": "story.item.navy_blanket", "location": "story.person.kell" },
            { "item_id": "story.item.ration_bar", "location": "story.person.vasko" },
            { "item_id": "story.item.steel_shim", "location": "story.person.adam" }
          ],
          "saved_utc": "2026-12-25T10:00:00Z"
        }
        """;

    private int _passed;
    private int _failed;

    public (int Passed, int Failed) Run()
    {
        Console.WriteLine($"{Tag} Starting");
        string temp = Path.Combine(Path.GetTempPath(), $"roguelancer_story5_{Environment.ProcessId}_{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            StrikeTiming();
            HitDetection();
            SingleDamage();
            GuardAndBalance();
            KnockdownAndRecovery();
            InputBuffer();
            PlayerControl();
            Opponent();
            AnimationActions();
            Retargeting();
            RealClips();
            FacilityFights(temp);
            RecoverySequence();
            StoryOutcome();
            Persistence(temp);
            ExistingStory(temp);
        }
        finally
        {
            try { Directory.Delete(temp, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        Console.WriteLine($"{Tag} RESULT: {_passed} passed, {_failed} failed");
        return (_passed, _failed);
    }

    private void Check(string label, bool ok, string detail = "")
    {
        if (ok) _passed++; else _failed++;
        Console.WriteLine($"{Tag} {(ok ? "PASS" : "FAIL")} {label}{(string.IsNullOrEmpty(detail) ? string.Empty : $" [{detail}]")}");
    }

    // ------------------------------------------------------------ rules

    /// <summary>Two fighters facing each other along +Z.</summary>
    private static (MeleeFighter A, MeleeFighter B, MeleeEngagement Fight) Pair(float distance = 1.0f, Func<Vector3, Vector3, bool>? clear = null)
    {
        MeleeFighter a = new("a") { Position = Vector3.Zero, YawDegrees = 0.0f };
        MeleeFighter b = new("b") { Position = new Vector3(0, 0, distance), YawDegrees = 180.0f };
        return (a, b, new MeleeEngagement(new[] { a, b }, clear));
    }

    private static List<MeleeEvent> Advance(MeleeEngagement fight, float seconds, float dt = Dt)
    {
        List<MeleeEvent> all = new();
        for (float t = 0; t < seconds - 0.0001f; t += dt) all.AddRange(fight.Update(dt));
        return all;
    }

    private void StrikeTiming()
    {
        foreach (MeleeAttack attack in new[] { MeleeMoves.Jab, MeleeMoves.Cross, MeleeMoves.Kick, MeleeMoves.SlowJab, MeleeMoves.Hook, MeleeMoves.SlowKick })
        {
            var (a, b, fight) = Pair();
            a.RequestAttack(attack);
            float hitAt = -1, readyAt = -1;
            List<MeleeState> order = new() { a.State };
            for (float t = Dt; t < 3.0f; t += Dt)
            {
                fight.Update(Dt);
                if (order[^1] != a.State) order.Add(a.State);
                if (hitAt < 0 && b.Health < 100) hitAt = t;
                if (readyAt < 0 && a.State == MeleeState.Ready) { readyAt = t; break; }
            }
            Check($"{attack.Id}: windup, active, recovery, ready; damage lands when the windup ends",
                order.SequenceEqual(new[] { MeleeState.Windup, MeleeState.Active, MeleeState.Recovery, MeleeState.Ready })
                && MathF.Abs(hitAt - attack.Windup) <= 2 * Dt && MathF.Abs(readyAt - attack.Total) <= 3 * Dt, $"hit {hitAt:0.00}s, ready {readyAt:0.00}s of {attack.Total:0.00}s");
        }
        Check("Player strikes start fast enough to feel immediate", MeleeMoves.Jab.Windup <= 0.21f && MeleeMoves.Cross.Windup <= 0.30f);
        Check("Every opponent strike is telegraphed longer than a person needs to react", new[] { MeleeMoves.SlowJab, MeleeMoves.Hook, MeleeMoves.SlowKick }.All(m => m.Windup >= 0.40f));
    }

    private void HitDetection()
    {
        float DamageAt(MeleeAttack attack, float distance, float attackerYaw, Func<Vector3, Vector3, bool>? clear = null, float height = 0.0f)
        {
            var (a, b, fight) = Pair(distance, clear);
            a.YawDegrees = attackerYaw;
            b.Position += new Vector3(0, height, 0);
            a.RequestAttack(attack);
            Advance(fight, attack.Total);
            return 100.0f - b.Health;
        }
        Check("A jab in reach connects", DamageAt(MeleeMoves.Jab, 1.2f, 0) == MeleeMoves.Jab.Damage);
        Check("A jab out of reach misses", DamageAt(MeleeMoves.Jab, 1.3f, 0) == 0);
        Check("A kick reaches further than a punch", DamageAt(MeleeMoves.Kick, 1.5f, 0) > 0 && DamageAt(MeleeMoves.Cross, 1.5f, 0) == 0 && DamageAt(MeleeMoves.Kick, 1.6f, 0) == 0);
        Check("Direction matters: slightly off still connects, sideways and backwards miss", DamageAt(MeleeMoves.Jab, 1.0f, 35) > 0 && DamageAt(MeleeMoves.Jab, 1.0f, -35) > 0
            && DamageAt(MeleeMoves.Jab, 1.0f, 50) == 0 && DamageAt(MeleeMoves.Jab, 1.0f, 180) == 0);
        Check("The angle wraps correctly at +/-180 degrees", DamageAt(MeleeMoves.Jab, 1.0f, 350) > 0 && DamageAt(MeleeMoves.Jab, 1.0f, -370) > 0);
        Check("Walls and bars stop a blow", DamageAt(MeleeMoves.Jab, 1.0f, 0, (_, _) => false) == 0);
        Check("Someone on another level is not hit", DamageAt(MeleeMoves.Jab, 1.0f, 0, null, 1.5f) == 0);
        var (x, y, dodge) = Pair();
        (x, y, dodge) = Pair();
        y.RequestAttack(MeleeMoves.Hook);
        Advance(dodge, 0.3f);
        x.RequestAttack(MeleeMoves.Jab);
        Advance(dodge, 0.6f);
        bool heavyLands = y.Health == 100 - MeleeMoves.Jab.Damage && x.Health == 100 - MeleeMoves.Hook.Damage;
        (x, y, dodge) = Pair();
        y.RequestAttack(MeleeMoves.SlowJab);
        Advance(dodge, 0.1f);
        x.RequestAttack(MeleeMoves.Jab);
        Advance(dodge, 0.6f);
        Check("A quick punch interrupts a light strike but not a heavy one", heavyLands && x.Health == 100 && y.Health == 100 - MeleeMoves.Jab.Damage);
        (x, y, dodge) = Pair();
        x.RequestAttack(MeleeMoves.Hook);
        Advance(dodge, 0.6f);
        y.Position = new Vector3(0, 0, 1.6f);
        Advance(dodge, 1.2f);
        Check("Stepping back during the windup avoids the strike", y.Health == 100);
    }

    private void SingleDamage()
    {
        foreach (float dt in new[] { 1 / 240f, 1 / 60f, 1 / 20f, 0.1f, 0.25f })
        {
            var (a, b, fight) = Pair();
            a.RequestAttack(MeleeMoves.Jab);
            List<MeleeEvent> events = Advance(fight, 0.75f, dt);
            Check($"One swing damages exactly once at {1 / dt:0} updates per second", b.Health == 100 - MeleeMoves.Jab.Damage && events.Count(e => e.Kind == MeleeEventKind.Hit) == 1, $"health {b.Health}");
        }
        var (c, d, engaged) = Pair();
        c.RequestAttack(MeleeMoves.Jab);
        Advance(engaged, MeleeMoves.Jab.Windup + 0.03f);
        for (int i = 0; i < 4; i++) { d.Position = new Vector3(0, 0, i % 2 == 0 ? 3.0f : 1.0f); engaged.Update(Dt); }
        Check("Leaving and re-entering reach during one swing does not hit again", d.Health == 100 - MeleeMoves.Jab.Damage);
        Advance(engaged, 1.0f);
        c.RequestAttack(MeleeMoves.Jab);
        d.Position = new Vector3(0, 0, 1.0f);
        Advance(engaged, 0.7f);
        Check("The next swing can hit again", d.Health == 100 - 2 * MeleeMoves.Jab.Damage);

        var (e, f, trade) = Pair();
        e.RequestAttack(MeleeMoves.Jab);
        f.RequestAttack(MeleeMoves.Jab);
        Advance(trade, 0.6f);
        Check("Two strikes landing together both count, whoever is listed first", e.Health == f.Health && e.Health < 100, $"{e.Health}/{f.Health}");
        bool refused = false;
        try { _ = new MeleeEngagement(new[] { new MeleeFighter("same"), new MeleeFighter("same") }); } catch (ArgumentException) { refused = true; }
        Check("Two fighters cannot share an id", refused);
    }

    private void GuardAndBalance()
    {
        var (a, b, fight) = Pair();
        b.SetGuard(true);
        a.RequestAttack(MeleeMoves.Hook);
        List<MeleeEvent> events = Advance(fight, 1.0f);
        Check("A guard facing the strike takes most of the damage away and keeps standing", b.State == MeleeState.Blocking && b.Health > 97 && b.Health < 100 && events.Any(e => e.Kind == MeleeEventKind.Blocked) && events.All(e => e.Kind != MeleeEventKind.Hit), $"health {b.Health:0.0}");
        (a, b, fight) = Pair();
        b.YawDegrees = 0;
        b.SetGuard(true);
        a.RequestAttack(MeleeMoves.Hook);
        Advance(fight, 1.0f);
        Check("A guard does not cover the back", b.Health == 100 - MeleeMoves.Hook.Damage);
        (a, b, fight) = Pair();
        b.SetGuard(true);
        a.RequestAttack(MeleeMoves.Kick);
        events = Advance(fight, 0.55f);
        Check("A kick breaks a guard: half damage and a stagger", b.State == MeleeState.Staggered && b.Health == 100 - MeleeMoves.Kick.Damage * 0.5f && events.Any(e => e.Kind == MeleeEventKind.GuardBroken));
        (a, b, fight) = Pair();
        for (int i = 0; i < 400; i++) { b.SetGuard(true); a.RequestAttack(MeleeMoves.Jab); fight.Update(0.05f); }
        Check("Blocked punches alone never finish anyone", b.Health >= 1.0f && !b.IsDown, $"health {b.Health:0.0}");

        (a, b, fight) = Pair();
        a.RequestAttack(MeleeMoves.Hook);
        events = Advance(fight, 0.85f);
        Check("A heavy hit interrupts with a flinch", b.State == MeleeState.Hit && b.MovementScale == 0);
        Advance(fight, 0.5f);
        Check("The flinch ends by itself and ordinary movement returns", b.State == MeleeState.Ready && b.MovementScale == 1.0f);
        Advance(fight, 0.4f);
        a.RequestAttack(MeleeMoves.Hook);
        events = Advance(fight, 0.85f);
        Check("Enough hits in a short time stagger", b.State == MeleeState.Staggered && events.Any(e => e.Kind == MeleeEventKind.Staggered));
        Advance(fight, 1.3f);
        Check("A stagger wears off", b.State == MeleeState.Ready);
        float lost = b.PoiseLost;
        a.RequestAttack(MeleeMoves.Jab);
        Advance(fight, 0.25f);
        float after = b.PoiseLost;
        Advance(fight, 3.0f);
        Check("Balance comes back with time", after > lost && b.PoiseLost == 0);
    }

    private void KnockdownAndRecovery()
    {
        var (a, b, fight) = Pair();
        b.SetGuard(true);
        a.RequestAttack(MeleeMoves.Kick);
        Advance(fight, 0.5f);
        b.SetGuard(false);
        Advance(fight, 0.6f);
        a.RequestAttack(MeleeMoves.Kick);
        List<MeleeEvent> events = Advance(fight, 0.5f);
        float health = b.Health;
        Check("A kick against a staggered fighter knocks him down", b.State == MeleeState.KnockedDown && events.Any(e => e.Kind == MeleeEventKind.KnockedDown), $"health {health}");
        b.RequestAttack(MeleeMoves.Jab);
        a.RequestAttack(MeleeMoves.Jab);
        List<MeleeState> states = new();
        bool acted = false, hurt = false;
        for (float t = 0; t < 4.0f; t += Dt)
        {
            if (b.IsDown) a.RequestAttack(MeleeMoves.Jab);
            fight.Update(Dt);
            if (b.IsDown && (b.MovementScale > 0 || b.CanTurn || b.IsAttacking)) acted = true;
            if (b.IsDown && b.Health != health) hurt = true;
            if (states.Count == 0 || states[^1] != b.State) states.Add(b.State);
            if (b.State == MeleeState.Ready) break;
        }
        Check("Down, getting up, then ready again, in that order", states.SequenceEqual(new[] { MeleeState.KnockedDown, MeleeState.GettingUp, MeleeState.Ready }), string.Join(">", states));
        Check("Nobody can hit, or act from, the floor", !acted && !hurt && b.Health == health);
        Check("There is a short grace after getting up", !b.CanBeHit);

        (a, b, fight) = Pair();
        events = new();
        for (int i = 0; i < 2000 && b.State != MeleeState.Incapacitated; i++) { b.Position = new Vector3(0, 0, 1); a.RequestAttack(MeleeMoves.Cross); events.AddRange(fight.Update(Dt)); }
        Check("Health at zero incapacitates, once", b.State == MeleeState.Incapacitated && b.Health == 0 && events.Count(e => e.Kind == MeleeEventKind.Incapacitated) == 1);
        Advance(fight, 5.0f);
        Check("An incapacitated fighter stays down until helped up", b.State == MeleeState.Incapacitated);
        b.Revive(30);
        Advance(fight, 2.0f);
        Check("Reviving gets him up with some health", b.State == MeleeState.Ready && b.Health == 30);
        b.Revive(80);
        Check("Reviving someone who is up does nothing", b.Health == 30);
        b.Restore();
        Check("Restoring gives full health", b.Health == 100 && b.State == MeleeState.Ready && b.CanBeHit);
    }

    private void InputBuffer()
    {
        var (a, _, fight) = Pair(5.0f);
        a.RequestAttack(MeleeMoves.Jab);
        Advance(fight, 0.40f);
        a.RequestAttack(MeleeMoves.Cross);
        Advance(fight, 0.20f);
        Check("A press during recovery becomes the next strike", a.Attack == MeleeMoves.Cross && a.State == MeleeState.Windup);
        (a, _, fight) = Pair(5.0f);
        a.RequestAttack(MeleeMoves.Kick);
        Advance(fight, 0.05f);
        a.RequestAttack(MeleeMoves.Jab);
        Advance(fight, 1.2f);
        Check("A press long before it could be used is forgotten", a.State == MeleeState.Ready);
        a.SetGuard(true);
        a.RequestAttack(MeleeMoves.Jab);
        Advance(fight, 0.7f);
        Check("Striking from a held guard returns to the guard", a.State == MeleeState.Blocking);
        a.SetGuard(false);
        Check("Releasing the guard returns to ordinary movement at once", a.State == MeleeState.Ready && a.MovementScale == 1.0f);
    }

    private void PlayerControl()
    {
        MouseState Mouse(bool left, bool right) => new(400, 300, 0, left ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, right ? ButtonState.Pressed : ButtonState.Released, ButtonState.Released, ButtonState.Released);
        KeyboardState none = new();
        MouseState idle = Mouse(false, false);
        MeleeInput Read(KeyboardState now, KeyboardState before, MouseState mouse, MouseState mouseBefore) => MeleePlayerControl.ReadInput(now, before, mouse, mouseBefore);
        Check("Left mouse or J punches, once per press", Read(none, none, Mouse(true, false), idle) == new MeleeInput(true, false, false) && Read(none, none, Mouse(true, false), Mouse(true, false)) == default
            && Read(new(Keys.J), none, idle, idle).Punch && !Read(new(Keys.J), new(Keys.J), idle, idle).Punch);
        Check("F or K kicks, once per press", Read(new(Keys.F), none, idle, idle) == new MeleeInput(false, true, false) && Read(new(Keys.K), none, idle, idle).Kick && !Read(new(Keys.F), new(Keys.F), idle, idle).Kick);
        Check("Right mouse or L guards for as long as it is held", Read(none, none, Mouse(false, true), Mouse(false, true)) == new MeleeInput(false, false, true) && Read(new(Keys.L), new(Keys.L), idle, idle).Guard && !Read(none, new(Keys.L), idle, Mouse(false, true)).Guard);
        Check("Movement, interaction and view keys are not combat buttons", Read(new(Keys.W, Keys.A, Keys.S, Keys.D, Keys.E, Keys.V, Keys.R, Keys.Space, Keys.Enter, Keys.D1), none, idle, idle) == default);

        MeleeFighter me = new("me"), him = new("him") { Position = new Vector3(1, 0, 1) };
        KeyboardState held = new(Keys.W, Keys.D, Keys.LeftShift, Keys.Space, Keys.E, Keys.F);
        KeyboardState filtered = MeleePlayerControl.FilterMovement(held, me);
        Check("In a fight only the step keys reach the walking controller", filtered.IsKeyDown(Keys.W) && filtered.IsKeyDown(Keys.D) && filtered.GetPressedKeys().Length == 2);
        me.RequestAttack(MeleeMoves.Jab);
        Check("No steps while striking", MeleePlayerControl.FilterMovement(held, me).GetPressedKeys().Length == 0);
        Check("Adam squares up to an opponent in view", MathF.Abs(MeleePlayerControl.FacingYaw(Vector3.Zero, 10, him) - 45) < 0.01f);
        Check("Turning the view away turns him away", MeleePlayerControl.FacingYaw(Vector3.Zero, 180, him) == 180);
        him.Position = new Vector3(0, 0, 6);
        Check("A distant opponent does not pull his facing", MeleePlayerControl.FacingYaw(Vector3.Zero, 20, him) == 20);
    }

    // ------------------------------------------------------------ opponent

    private void Opponent()
    {
        MeleeFighter self = new("npc") { Position = new Vector3(0, 0, 5), YawDegrees = 180 }, target = new("adam");
        MeleeBrain brain = new(new Random(1));
        MeleeIntent intent = brain.Update(Dt, self, target);
        Check("The opponent closes in when far away", intent.Velocity.Z < -1.0f && intent.Attack == null && MathF.Abs(MathF.Abs(intent.FaceYawDegrees) - 180) < 0.1f);

        self.Position = new Vector3(0, 0, 1);
        HashSet<string> used = new();
        List<float> gaps = new();
        float since = 0;
        for (int i = 0; i < 20000; i++)
        {
            intent = brain.Update(Dt, self, target);
            since += Dt;
            if (intent.Attack is not { } attack) continue;
            used.Add(attack.Id);
            gaps.Add(since);
            since = 0;
        }
        Check("In reach it mixes jabs, hooks and kicks, all telegraphed", used.SetEquals(new[] { MeleeMoves.SlowJab.Id, MeleeMoves.Hook.Id, MeleeMoves.SlowKick.Id }), string.Join(",", used));
        Check("It leaves pauses between strikes", gaps.Skip(1).All(g => g >= 0.5f), $"shortest {gaps.Skip(1).Min():0.00}s over {gaps.Count} strikes");

        target.SetGuard(true);
        int kicks = 0, strikes = 0;
        for (int i = 0; i < 20000; i++) if (brain.Update(Dt, self, target).Attack is { } attack) { strikes++; if (attack.BreaksGuard) kicks++; }
        Check("Against a player who only blocks it mostly kicks", kicks > strikes * 0.6f, $"{kicks}/{strikes}");
        target.SetGuard(false);

        int guarded = 0;
        for (int round = 0; round < 200; round++)
        {
            target.Restore();
            target.RequestAttack(MeleeMoves.Jab);
            bool seen = false;
            for (int i = 0; i < 30; i++) seen |= brain.Update(Dt, self, target).Guard;
            if (seen) guarded++;
            for (int i = 0; i < 60; i++) brain.Update(Dt, self, target);
        }
        Check("It guards against some strikes, not all", guarded is > 30 and < 130, $"{guarded}/200");

        MeleeBrain one = new(new Random(9)), two = new(new Random(9));
        target.Restore();
        Check("The same seed gives the same opponent", Enumerable.Range(0, 2000).All(_ => one.Update(Dt, self, target) == two.Update(Dt, self, target)));
        MeleeFighter down = new("down");
        MeleeEngagement finish = new(new[] { self, down });
        self.YawDegrees = 180;
        for (int i = 0; i < 3000 && down.State != MeleeState.Incapacitated; i++) { self.RequestAttack(MeleeMoves.Hook); finish.Update(Dt); }
        Check("It does not attack someone on the floor", down.State == MeleeState.Incapacitated && Enumerable.Range(0, 600).All(_ => brain.Update(Dt, self, down).Attack == null));
    }

    // ------------------------------------------------------------ animation

    private static CharacterGltfAsset Skeleton(string prefix, float hipHeight, float scale, NQuaternion armature, NQuaternion armRest)
    {
        CharacterGltfNode Node(string name, int parent, NVector3 t, NQuaternion r, float s = 1.0f) => new() { Name = name, ParentIndex = parent, MeshIndex = -1, SkinIndex = -1, Translation = t, Rotation = r, Scale = new NVector3(s) };
        NVector3 hips = NVector3.Transform(new NVector3(0, hipHeight, 0), NQuaternion.Inverse(armature)) / scale;
        string[] chain = { "Spine", "Head", "LeftArm", "LeftForeArm", "RightArm", "RightForeArm", "LeftUpLeg", "LeftLeg", "RightUpLeg", "RightLeg" };
        int[] parents = { 1, 2, 2, 4, 2, 6, 1, 8, 1, 10 };
        List<CharacterGltfNode> nodes = new() { Node("Armature", -1, NVector3.Zero, armature, scale), Node(prefix + "Hips", 0, hips, NQuaternion.Identity) };
        for (int i = 0; i < chain.Length; i++) nodes.Add(Node(prefix + chain[i], parents[i], new NVector3(0, 0.1f / scale, 0), chain[i].EndsWith("Arm", StringComparison.Ordinal) ? armRest : NQuaternion.Identity));
        return new CharacterGltfAsset
        {
            SourcePath = "(synthetic STORY5 skeleton)", Nodes = nodes, Primitives = new List<CharacterGltfPrimitive>(), Materials = new List<CharacterGltfMaterial>(), ImageBytes = new List<byte[]?>(),
            Skin = new CharacterGltfSkin { JointNodeIndices = Array.Empty<int>(), InverseBindMatrices = Array.Empty<NMatrix>() },
        };
    }

    private static CharacterGltfAnimationClip ArmClip(CharacterGltfAsset asset, string prefix, NVector3 hipOffset)
    {
        float[] times = { 0, 1, 2 };
        int arm = asset.Nodes.ToList().FindIndex(n => n.Name == prefix + "LeftArm"), hips = 1;
        NQuaternion rest = asset.Nodes[arm].Rotation;
        NVector3 start = asset.Nodes[hips].Translation;
        NMatrix.Invert(asset.Nodes[0].LocalMatrix, out NMatrix toLocal);
        NVector3 local = NVector3.TransformNormal(hipOffset, toLocal);
        return new CharacterGltfAnimationClip("arm", 2.0f, new Dictionary<int, CharacterGltfNodeCurves>
        {
            [arm] = new() { Rotation = new CharacterGltfCurve<NQuaternion>(times, new[] { rest, NQuaternion.CreateFromYawPitchRoll(0, 0, 1.0f) * rest, rest }, false, NQuaternion.Slerp) },
            [hips] = new() { Translation = new CharacterGltfCurve<NVector3>(times, new[] { start, start + local, start }, false, NVector3.Lerp) },
        }, new Dictionary<int, string> { [arm] = prefix + "LeftArm", [hips] = prefix + "Hips" });
    }

    private static NMatrix[] Globals(CharacterGltfAsset asset, NMatrix[] local)
    {
        NMatrix[] result = new NMatrix[local.Length];
        for (int i = 0; i < local.Length; i++)
        {
            NMatrix m = local[i];
            for (int p = asset.Nodes[i].ParentIndex; p >= 0; p = asset.Nodes[p].ParentIndex) m *= local[p];
            result[i] = m;
        }
        return result;
    }

    private static bool PosesDiffer(NMatrix[] a, NMatrix[] b, float by = 0.02f) => a.Zip(b).Any(p => MathF.Abs(p.First.M11 - p.Second.M11) + MathF.Abs(p.First.M12 - p.Second.M12) + MathF.Abs(p.First.M42 - p.Second.M42) > by);

    private void AnimationActions()
    {
        CharacterGltfAsset model = Skeleton("mixamorig:", 1.0f, 1.0f, NQuaternion.Identity, NQuaternion.Identity);
        CharacterGltfAnimationClip clip = ArmClip(model, "mixamorig:", new NVector3(0, -0.5f, 0));
        CharacterActionClip once = new("once", clip, 0.2f, 1.0f, 1.8f), loop = new("loop", clip, 0.5f, 1.0f, 1.0f, CharacterActionMode.PingPong), back = new("back", clip, 1.8f, 1.0f, 0.2f);
        Check("The mark is reached exactly after the lead time, the end after the follow time", once.ClipTimeAt(0, 0.3f, 0.5f) == 0.2f && MathF.Abs(once.ClipTimeAt(0.3f, 0.3f, 0.5f) - 1.0f) < 0.001f
            && MathF.Abs(once.ClipTimeAt(0.8f, 0.3f, 0.5f) - 1.8f) < 0.001f && MathF.Abs(once.ClipTimeAt(9, 0.3f, 0.5f) - 1.8f) < 0.001f);
        Check("A segment can play backwards", back.ClipTimeAt(0, 1, 1) == 1.8f && MathF.Abs(back.ClipTimeAt(5, 1, 1) - 0.2f) < 0.001f);
        Check("A ping-pong segment never jumps", Enumerable.Range(0, 400).All(i => MathF.Abs(loop.ClipTimeAt(i * 0.01f, 0, 0) - loop.ClipTimeAt((i + 1) * 0.01f, 0, 0)) < 0.011f && loop.ClipTimeAt(i * 0.01f, 0, 0) is >= 0.5f and <= 1.0f));

        CharacterAnimationController controller = new(model, new Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?>());
        NMatrix[] rest = (NMatrix[])controller.EvaluateLocalPose(false).Clone();
        controller.PlayAction(once, 0.3f, 0.5f);
        controller.SetState(CharacterAnimationState.WalkForward);
        for (int i = 0; i < 18; i++) { controller.Update(Dt); controller.EvaluateLocalPose(false); }
        NMatrix[] strike = (NMatrix[])controller.EvaluateLocalPose(false).Clone();
        Check("An action plays over the locomotion state", controller.Action == once && controller.State == CharacterAnimationState.WalkForward && PosesDiffer(rest, strike, 0.3f) && !controller.IsActionFinished);
        for (int i = 0; i < 40; i++) controller.Update(Dt);
        Check("It finishes and holds its last pose", controller.IsActionFinished && controller.Action == once);
        controller.StopAction();
        float largest = 0;
        NMatrix[] previous = (NMatrix[])controller.EvaluateLocalPose(false).Clone();
        for (int i = 0; i < 20; i++)
        {
            controller.Update(Dt);
            NMatrix[] now = (NMatrix[])controller.EvaluateLocalPose(false).Clone();
            largest = MathF.Max(largest, now.Zip(previous).Max(p => MathF.Abs(p.First.M42 - p.Second.M42)));
            previous = now;
        }
        Check("Stopping blends back to locomotion without a jump", controller.Action == null && !PosesDiffer(rest, previous) && largest < 0.10f, $"largest step {largest:0.000}");
        controller.PlayAction(once, 0.3f);
        controller.Reset();
        Check("Resetting the character clears the action", controller.Action == null && !PosesDiffer(rest, controller.EvaluateLocalPose(false)));

        Dictionary<MeleeAnimation, CharacterActionClip> clips = Enum.GetValues<MeleeAnimation>().ToDictionary(a => a, a => new CharacterActionClip(a.ToString(), clip, 0.2f, 1.0f, 1.8f));
        MeleeAnimator animator = new(controller, clips);
        var (me, him, fight) = Pair();
        List<MeleeAnimation?> shown = new();
        void Step(float seconds, Action? each = null, bool moving = false)
        {
            for (float t = 0; t < seconds; t += Dt)
            {
                each?.Invoke();
                fight.Update(Dt);
                animator.Update(me, moving);
                controller.Update(Dt);
                if (shown.Count == 0 || shown[^1] != animator.Playing) shown.Add(animator.Playing);
            }
        }
        Step(0.1f);
        me.RequestAttack(MeleeMoves.Jab);
        Step(0.7f);
        Step(0.1f, null, moving: true);
        me.SetGuard(true);
        Step(0.2f);
        me.SetGuard(false);
        Step(0.1f);
        him.RequestAttack(MeleeMoves.Hook);
        Step(1.6f);
        Check("Stance, strike, stance, steps, guard, stance, flinch, stance: each state shows its own clip", shown.SequenceEqual(new MeleeAnimation?[]
            { MeleeAnimation.Stance, MeleeAnimation.Jab, MeleeAnimation.Stance, null, MeleeAnimation.Block, MeleeAnimation.Stance, MeleeAnimation.Hit, MeleeAnimation.Stance }), string.Join(">", shown.Select(s => s?.ToString() ?? "steps")));
        shown.Clear();
        Step(12.0f, () => { me.Position = Vector3.Zero; if (me.State != MeleeState.Incapacitated) him.RequestAttack(MeleeMoves.Hook); });
        Check("Losing ends on the floor and stays there", shown[^1] == MeleeAnimation.Fall && shown.Contains(MeleeAnimation.Stagger) && controller.IsActionFinished);
        me.Revive(20);
        Step(2.0f);
        Check("Recovering gets up and returns to the stance", shown[^2] == MeleeAnimation.GetUp && shown[^1] == MeleeAnimation.Stance);
        animator.Stop();
        Check("After the fight ordinary animation is back", controller.Action == null && animator.Playing == null);
        MeleeAnimator bare = new(null, new Dictionary<MeleeAnimation, CharacterActionClip>());
        bare.Update(me, false);
        bare.Stop();
        Check("A character without a model or clips fights without animation", bare.Playing == null);
    }

    private void Retargeting()
    {
        NQuaternion zUp = NQuaternion.CreateFromAxisAngle(NVector3.UnitX, -MathF.PI / 2);
        CharacterGltfAsset source = Skeleton("mixamorig:", 1.0f, 0.01f, zUp, NQuaternion.CreateFromYawPitchRoll(0, 0, 0.4f));
        CharacterGltfAsset target = Skeleton("mixamorig7:", 0.9f, 1.0f, NQuaternion.Identity, NQuaternion.Identity);
        CharacterGltfAnimationClip clip = ArmClip(source, "mixamorig:", new NVector3(0.4f, -0.5f, 0));
        NMatrix[] Sample(CharacterGltfAsset asset, CharacterGltfAnimationClip? c, float time) => Globals(asset, asset.Nodes.Select((n, i) => c?.SampleLocal(n, i, time, -1, false) ?? n.LocalMatrix).ToArray());
        CharacterGltfAnimationClip mapped = CharacterClipRetargeter.Retarget(source, clip, target, 0.25f);
        NMatrix[] sourceRest = Sample(source, null, 0), sourcePose = Sample(source, clip, 1), targetRest = Sample(target, null, 0), targetPose = Sample(target, mapped, 1);
        NQuaternion Turn(NMatrix rest, NMatrix pose)
        {
            NMatrix.Decompose(rest, out _, out NQuaternion a, out _);
            NMatrix.Decompose(pose, out _, out NQuaternion b, out _);
            return NQuaternion.Normalize(b * NQuaternion.Inverse(a));
        }
        float worst = Enumerable.Range(1, source.Nodes.Count - 1).Max(i => 1 - MathF.Abs(NQuaternion.Dot(Turn(sourceRest[i], sourcePose[i]), Turn(targetRest[i], targetPose[i]))));
        Check("Every bone turns as much as in the source, across prefix, axis, unit and rest-pose differences", worst < 0.0001f, $"worst {worst:0.000000}");
        Check("The hips sink in proportion to the target's height", MathF.Abs(targetPose[1].M42 - 0.45f) < 0.001f, $"{targetPose[1].M42:0.000} m from 0.900 m");
        Check("Travel is reduced as asked", MathF.Abs(mapped.CurvesOf(1)!.Translation!.Sample(1).X - 0.09f) < 0.001f, $"{mapped.CurvesOf(1)!.Translation!.Sample(1).X:0.000} m");
        Check("The target keeps its own bone lengths", target.Nodes.Skip(2).Select((n, i) => (n, i)).All(p => mapped.CurvesOf(p.i + 2)?.Translation == null));
        Check("Bone names are matched across Mixamo prefixes only", CharacterClipRetargeter.BoneName("mixamorig7:Hips") == "Hips" && CharacterClipRetargeter.BoneName("mixamorig_LeftArm") == "LeftArm" && CharacterClipRetargeter.BoneName("Armature") == null && CharacterClipRetargeter.BoneName("mixamorig:") == null);
        CharacterGltfAsset stranger = Skeleton("bone_", 1, 1, NQuaternion.Identity, NQuaternion.Identity);
        bool refused = false;
        try { CharacterClipRetargeter.Retarget(source, clip, stranger); } catch (InvalidDataException) { refused = true; }
        Check("A different skeleton is refused, not deformed", refused);
        MeleeClipLibrary empty = new(new[] { Path.Combine(Path.GetTempPath(), "roguelancer-no-such-folder") });
        Check("Missing clip files are reported and leave combat without animation", empty.For(new CharacterAsset("x", target, new Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?>(), CharacterModelConfiguration.AdamMixamo)).Count == 0
            && empty.Problems.Count == MeleeClipLibrary.FileNames.Count && empty.For(null).Count == 0);
    }

    /// <summary>The real clips are git-ignored. When they are here they must fit; when they are not, that is reported and is not a failure.</summary>
    private void RealClips()
    {
        string? root = StoryCharacterCatalog.DefaultRoots().FirstOrDefault(r => Directory.Exists(Path.Combine(r, "Combat", "Animations")));
        string? adam = StoryCharacterCatalog.DefaultRoots().Select(r => Path.Combine(r, "Prototype", "Models", "GuyWalking2.glb")).FirstOrDefault(File.Exists);
        string? swat = StoryCharacterCatalog.DefaultRoots().Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*.glb", SearchOption.AllDirectories)).FirstOrDefault(f => f.Contains("swat", StringComparison.OrdinalIgnoreCase) && f.Contains("Models", StringComparison.OrdinalIgnoreCase));
        if (root == null || adam == null && swat == null)
        {
            Console.WriteLine($"{Tag} NOTE local combat clips or character models are not installed; the real-asset checks were not run (clips={root != null}, adam={adam != null}, swat={swat != null})");
            return;
        }
        MeleeClipLibrary library = new(new[] { root });
        foreach (string path in new[] { adam, swat }.OfType<string>())
        {
            CharacterGltfAsset model = CharacterGltfAsset.Load(path, extractImages: false);
            CharacterAsset asset = new(Path.GetFileName(path), model, new Dictionary<CharacterAnimationState, CharacterGltfAnimationClip?>(), CharacterModelConfiguration.AdamMixamo);
            IReadOnlyDictionary<MeleeAnimation, CharacterActionClip> clips = library.For(asset);
            Check($"All {Enum.GetValues<MeleeAnimation>().Length} combat actions fit {asset.AssetId}", clips.Count == Enum.GetValues<MeleeAnimation>().Length, string.Join("; ", library.Problems));
            if (clips.Count == 0) continue;
            int hips = model.Nodes.ToList().FindIndex(n => CharacterClipRetargeter.BoneName(n.Name) == "Hips"), head = model.Nodes.ToList().FindIndex(n => CharacterClipRetargeter.BoneName(n.Name) == "Head");
            NMatrix[] At(CharacterActionClip c, float time) => Globals(model, model.Nodes.Select((n, i) => c.Clip.SampleLocal(n, i, time, model.FindRootLikeNode(), false)).ToArray());
            Check($"{asset.AssetId}: cuts lie inside their clips", clips.Values.All(c => new[] { c.Start, c.Mark, c.End }.All(t => t >= 0 && t <= c.Clip.Duration + 0.01f)));
            float standing = At(clips[MeleeAnimation.Stance], clips[MeleeAnimation.Stance].Start)[head].M42;
            NMatrix[] floor = At(clips[MeleeAnimation.Fall], clips[MeleeAnimation.Fall].End);
            Check($"{asset.AssetId}: stands in the stance and lies on the floor after the fall", standing is > 1.2f and < 2.0f && floor[head].M42 is > -0.1f and < 0.45f && floor[hips].M42 is > -0.05f and < 0.4f, $"head {standing:0.00} m -> {floor[head].M42:0.00} m, hips {floor[hips].M42:0.00} m");
            Check($"{asset.AssetId}: getting up starts on the floor and ends upright", At(clips[MeleeAnimation.GetUp], clips[MeleeAnimation.GetUp].Start)[head].M42 < 0.6f && At(clips[MeleeAnimation.GetUp], clips[MeleeAnimation.GetUp].End)[head].M42 > 1.2f);
            foreach (MeleeAnimation strike in new[] { MeleeAnimation.Jab, MeleeAnimation.Cross, MeleeAnimation.Hook, MeleeAnimation.Kick })
            {
                CharacterActionClip c = clips[strike];
                int[] limbs = model.Nodes.Select((n, i) => (Bone: CharacterClipRetargeter.BoneName(n.Name), i)).Where(p => strike == MeleeAnimation.Kick ? p.Bone is "LeftFoot" or "RightFoot" : p.Bone is "LeftHand" or "RightHand").Select(p => p.i).ToArray();
                float Reach(float time) { NMatrix[] g = At(c, time); return limbs.Max(l => new NVector3(g[l].M41 - g[hips].M41, 0, g[l].M43 - g[hips].M43).Length()); }
                Check($"{asset.AssetId}: the {strike.ToString().ToLowerInvariant()} is extended at its mark", Reach(c.Mark) > 0.40f && Reach(c.Mark) > Reach(c.Start), $"{Reach(c.Start):0.00} m -> {Reach(c.Mark):0.00} m");
            }
        }
    }

    // ------------------------------------------------------------ whole fights in the facility

    private sealed class Arena : IDisposable
    {
        public readonly DetentionFacilityScene Scene = new();
        public readonly DetentionPopulation Population = new();
        private readonly StoryCharacterAssetLibrary _library;
        public readonly PlayerCharacter Adam;
        public OnFootCharacter Dray = null!;
        public MeleeEncounter Fight = null!;
        public float CameraYaw;
        public int Overlaps, OutOfArea;
        public readonly List<MeleeEvent> Log = new();

        public Arena(string emptyRoot, int seed)
        {
            _library = new StoryCharacterAssetLibrary(new[] { emptyRoot });
            Adam = new PlayerCharacter(Scene);
            Enter(seed);
        }

        public void Enter(int seed)
        {
            Scene.ResetSession();
            Population.Populate(Scene, _library);
            Adam.ResetToSpawn();
            Dray = Population.Find(StoryBrawlIds.DrayNpcId)!;
            Fight = new MeleeEncounter(StoryBrawlIds.AdamFighterId, Dray, Scene, StoryBrawl.Settings(Dray.Placement), new MeleeBrain(new Random(seed), StoryBrawl.DrayTemper),
                Scene.Geometry.IsSegmentClear, Scene.MoveCharacterObstacle, opponentProfile: StoryBrawl.DrayProfile);
        }

        public void GoToDray() => Adam.Teleport(new Vector3(-0.8f, 0, 36.7f), -30);

        public void Step(StoryFightDriver.Command command)
        {
            Vector3 to = Dray.Position - Adam.Position;
            CameraYaw = MathHelper.ToDegrees(MathF.Atan2(to.X, to.Z));
            if (Fight.IsFighting && Fight.Player.CanTurn) Adam.FaceToward(MeleePlayerControl.FacingYaw(Adam.Position, CameraYaw, Fight.Opponent), MeleePlayerControl.TurnDegreesPerSecond * Dt);
            Adam.Displace(MeleeFighter.ForwardOf(CameraYaw) * command.Ahead * 3.0f * MeleePlayerControl.PaceScale * (Fight.IsFighting ? Fight.Player.MovementScale : 1.0f) * Dt);
            Population.Update(Dt, Adam.Position);
            Log.AddRange(Fight.Update(Dt, Adam.Position, Adam.YawDegrees, command.Input));
            Adam.Displace(Fight.Player.TakePush(Dt));
            Vector2 a = new(Adam.Position.X, Adam.Position.Z), d = new(Dray.Position.X, Dray.Position.Z);
            if (Vector2.Distance(a, d) < CapsuleControllerMath.Radius + OnFootCharacter.CollisionRadius - 0.03f) Overlaps++;
            if (Scene.Geometry.OverlapsSolid(Dray.Position, OnFootCharacter.CollisionRadius - 0.06f, OnFootCharacter.Height, out _) || Scene.Geometry.OverlapsSolid(Adam.Position, CapsuleControllerMath.Radius - 0.02f, CapsuleControllerMath.StandingHeight, out _)
                || Scene.AreaAt(Adam.Position)?.Id != "lndf04.common" || Scene.AreaAt(Dray.Position)?.Id != "lndf04.common") OutOfArea++;
        }

        public float FightOn(Func<MeleeEncounter, StoryFightDriver.Command> player, float limit = 180.0f)
        {
            Fight.Begin();
            float time = 0;
            while (Fight.IsFighting && time < limit) { Step(player(Fight)); time += Dt; }
            return time;
        }

        public void Wait(float seconds) { for (float t = 0; t < seconds; t += Dt) Step(default); }

        public void Dispose()
        {
            Population.Dispose();
            _library.Dispose();
            Scene.Dispose();
        }
    }

    private void FacilityFights(string temp)
    {
        string root = Path.Combine(temp, "no-characters");
        Directory.CreateDirectory(root);
        using Arena arena = new(root, 1);
        Vector3 home = arena.Dray.Position;
        arena.GoToDray();
        Check("There is clear floor in front of Dray, in an area Adam may use", arena.Scene.AreaAt(arena.Adam.Position)?.PrisonerAccessible == true && !arena.Scene.Geometry.OverlapsSolid(arena.Adam.Position, CapsuleControllerMath.Radius, CapsuleControllerMath.StandingHeight, out _)
            && Vector3.Distance(arena.Adam.Position, home) < StoryOpeningInteractions.TalkRadius);
        arena.Wait(1.0f);
        Check("Nothing happens before the fight is accepted", arena.Log.Count == 0 && arena.Fight.OpponentIsAvailable && arena.Dray.Position == home);

        float homeYaw = arena.Dray.YawDegrees;
        arena.Fight.TurnToPlayer();
        arena.Wait(1.5f);
        bool turned = arena.Fight.Opponent.AngleTo(arena.Adam.Position) < 2 && arena.Dray.Position == home && arena.Fight.OpponentIsAvailable;
        arena.Adam.Teleport(new Vector3(-0.9f, 0, 25.5f), 0);
        arena.Wait(2.0f);
        Check("Dray turns to someone who talks to him, and back when they leave", turned && MathF.Abs(arena.Dray.YawDegrees - homeYaw) < 3 && arena.Fight.OpponentIsAvailable);
        arena.GoToDray();
        arena.Wait(Dt);

        Check("The fight starts by squaring up, and cannot be started twice", arena.Fight.Begin() && arena.Fight.Phase == MeleeEncounterPhase.SquaringUp && !arena.Fight.Begin());
        for (float t = 0; t < 1.2f; t += Dt) arena.Step(new(0, new MeleeInput(true, true, false)));
        Check("Nobody can be hit while squaring up", arena.Fight.Player.Health == 100 && arena.Fight.Opponent.Health == arena.Fight.Opponent.Profile.MaxHealth && arena.Log.Count == 0);

        int won = 0, lostPassive = 0, reckless = 0;
        List<float> winTimes = new(), lossTimes = new(), health = new(), recklessHealth = new();
        const int rounds = 12;
        for (int seed = 0; seed < rounds; seed++)
        {
            arena.Enter(100 + seed);
            arena.GoToDray();
            winTimes.Add(arena.FightOn(StoryFightDriver.Careful));
            if (arena.Fight.Phase == MeleeEncounterPhase.Won) won++;
            health.Add(arena.Fight.Player.Health);
            arena.Enter(100 + seed);
            arena.GoToDray();
            lossTimes.Add(arena.FightOn(StoryFightDriver.Passive));
            if (arena.Fight.Phase == MeleeEncounterPhase.Lost) lostPassive++;
            arena.Enter(100 + seed);
            arena.GoToDray();
            arena.FightOn(StoryFightDriver.Reckless);
            if (arena.Fight.Phase == MeleeEncounterPhase.Won) reckless++;
            recklessHealth.Add(arena.Fight.Player.Health);
        }
        Check("A player who blocks, steps back and answers wins every time", won == rounds, $"{won}/{rounds}, {winTimes.Min():0}-{winTimes.Max():0} s, health left {health.Min():0}-{health.Max():0}");
        Check("A player who does nothing loses every time", lostPassive == rounds, $"{lostPassive}/{rounds}, {lossTimes.Min():0}-{lossTimes.Max():0} s");
        Console.WriteLine($"{Tag} NOTE a player who only punches wins {reckless}/{rounds}, health left {recklessHealth.Min():0}-{recklessHealth.Max():0}");
        Check("Neither body passes through the other, furniture or walls, or leaves the common area", arena.Overlaps == 0 && arena.OutOfArea == 0, $"overlaps {arena.Overlaps}, outside {arena.OutOfArea}");
        Check("Every strike in all those fights hit at most once", OneHitPerStrike(arena.Log), $"{arena.Log.Count(e => e.Kind == MeleeEventKind.AttackStarted)} strikes, {arena.Log.Count(e => e.Kind is MeleeEventKind.Hit or MeleeEventKind.Blocked)} landed");

        arena.Enter(5);
        arena.GoToDray();
        arena.Log.Clear();
        arena.FightOn(StoryFightDriver.Reckless);
        string[] punches = arena.Log.Where(e => e.Kind == MeleeEventKind.AttackStarted && e.FighterId == StoryBrawlIds.AdamFighterId).Select(e => e.AttackId!).ToArray();
        Check("However fast the punch button is pressed, a cross only follows a jab", punches.Contains(MeleeMoves.Cross.Id) && punches[0] == MeleeMoves.Jab.Id && punches.Zip(punches.Skip(1)).All(p => p.First != MeleeMoves.Cross.Id || p.Second == MeleeMoves.Jab.Id));
        int stuck = 0;
        for (int seed = 0; seed < 30; seed++)
        {
            arena.Enter(200 + seed);
            arena.GoToDray();
            arena.FightOn(StoryFightDriver.Careful);
            arena.Wait(6.0f);
            if (arena.Fight.Phase != MeleeEncounterPhase.Idle || arena.Fight.Opponent.State != MeleeState.Ready) stuck++;
        }
        Check("Whatever Dray was doing when he fell, he always gets back to normal", stuck == 0, $"{stuck}/30 stuck");

        // After a win: Dray gets up, walks home and can be fought again.
        arena.Enter(7);
        arena.GoToDray();
        arena.FightOn(StoryFightDriver.Careful);
        bool down = arena.Fight.Phase == MeleeEncounterPhase.Won && arena.Fight.Opponent.State == MeleeState.Incapacitated && !arena.Fight.OpponentIsAvailable && !arena.Fight.Begin();
        arena.Adam.Teleport(new Vector3(-0.9f, 0, 25.5f), 0);
        arena.Wait(20.0f);
        Check("A beaten Dray stays down a moment, gets up and walks back to the screen", down && arena.Fight.OpponentIsAvailable && Vector3.Distance(arena.Dray.Position, home) < 0.6f && arena.Dray.YawDegrees is > -4 and < 4, $"{Vector3.Distance(arena.Dray.Position, home):0.00} m from his place");
        CharacterObstacle footprint = arena.Scene.CharacterObstacles.Single(o => o.Id == Dray);
        Check("His collision footprint went with him, and nobody was duplicated", footprint.Position == arena.Dray.Position && arena.Scene.CharacterObstacles.Count == arena.Population.Characters.Count);

        // Leaving, and repeated fights in one visit.
        arena.GoToDray();
        arena.Fight.Begin();
        arena.Wait(2.0f);
        arena.Adam.Teleport(new Vector3(-0.9f, 0, 25.5f), 180);
        arena.Step(default);
        Check("Walking away breaks the fight off with no result", !arena.Fight.IsFighting && arena.Fight.WasCalledOff && arena.Fight.Phase == MeleeEncounterPhase.Idle);
        arena.Wait(15.0f);
        int results = 0;
        for (int i = 0; i < 6; i++)
        {
            arena.GoToDray();
            arena.FightOn(i % 2 == 0 ? StoryFightDriver.Passive : StoryFightDriver.Careful);
            if (arena.Fight.Phase == (i % 2 == 0 ? MeleeEncounterPhase.Lost : MeleeEncounterPhase.Won) ) results++;
            if (arena.Fight.Phase == MeleeEncounterPhase.Lost) { arena.Fight.Reset(); arena.Adam.ResetToSpawn(); }
            else { arena.Adam.Teleport(new Vector3(-0.9f, 0, 25.5f), 0); arena.Wait(20.0f); }
        }
        Check("Six fights in one visit, lost and won in turn, all start fresh and all finish", results == 6 && arena.Fight.OpponentIsAvailable && arena.Fight.Begin() && arena.Fight.Player.Health == 100 && arena.Fight.Opponent.Health == arena.Fight.Opponent.Profile.MaxHealth, $"{results}/6");
        arena.Enter(3);
        Check("Re-entering the facility puts Dray back, healthy, once", arena.Dray.Position == home && arena.Fight.OpponentIsAvailable && arena.Population.Characters.Count(c => c.Id == Dray) == 1);
        string[] restricted = arena.Scene.Doors.Values.Where(d => d.Restricted).Select(d => d.Id).ToArray();
        Check("No fight opened a restricted door", restricted.Length > 0 && restricted.All(id => !arena.Scene.TryOperateDoor(id, out _)));
    }

    private static bool OneHitPerStrike(IEnumerable<MeleeEvent> log)
    {
        Dictionary<string, int> landed = new();
        foreach (MeleeEvent e in log)
        {
            if (e.Kind == MeleeEventKind.AttackStarted) landed[e.FighterId] = 0;
            else if (e.Kind is MeleeEventKind.Hit or MeleeEventKind.Blocked && ++landed[e.ByFighterId!] > 1) return false;
        }
        return true;
    }

    private void RecoverySequence()
    {
        DefeatRecovery recovery = new();
        int moved = 0;
        float darknessWhenMoved = -1;
        Check("A recovery starts once", recovery.Begin(() => { moved++; darknessWhenMoved = recovery.Darkness; }, "text") && !recovery.Begin(() => moved += 100));
        List<DefeatRecoveryPhase> phases = new() { recovery.Phase };
        bool done = false;
        float time = 0;
        for (; time < 20 && !done; time += Dt)
        {
            done = recovery.Update(Dt);
            if (phases[^1] != recovery.Phase) phases.Add(recovery.Phase);
        }
        Check("Down, fade out, dark, fade in, back in control", done && phases.SequenceEqual(new[] { DefeatRecoveryPhase.Down, DefeatRecoveryPhase.FadingOut, DefeatRecoveryPhase.Dark, DefeatRecoveryPhase.FadingIn, DefeatRecoveryPhase.Inactive }), $"{time:0.0} s");
        Check("Adam is moved exactly once, unseen", moved == 1 && darknessWhenMoved == 1.0f);
        Check("The view is clear again and the sequence can be used again", recovery.Darkness == 0 && !recovery.IsActive && recovery.Begin(() => moved++));
        recovery.Cancel();
        for (int i = 0; i < 600; i++) recovery.Update(Dt);
        Check("Leaving the facility cancels it", moved == 1 && !recovery.IsActive && recovery.Darkness == 0);
    }

    // ------------------------------------------------------------ story

    private sealed class Game
    {
        public readonly StoryOpeningObjective Progress;
        public readonly StoryEscapePlanning Planning;
        public readonly StoryBarter Barter;
        public readonly StoryBrawl Brawl;

        public Game(StoryOpeningObjective progress)
        {
            Progress = progress;
            Planning = new StoryEscapePlanning(progress);
            Barter = new StoryBarter(progress, Planning);
            Brawl = new StoryBrawl(progress, Barter);
        }

        public string Items => string.Join(", ", Progress.Possessions.Select(p => $"{p.ItemId}@{p.Location}"));
    }

    private static (Game Game, List<string> Warnings, StoryProgressLoadStatus Status) Load(string path)
    {
        List<string> warnings = new();
        StoryProgressLoadStatus status = new StoryProgressStore(path).TryLoad(out StoryProgressData? data, out _);
        return (new Game(StoryOpeningObjective.FromData(data, warnings)), warnings, status);
    }

    private static Game AfterStory4(bool diversion = false)
    {
        StoryOpeningObjective o = StoryOpeningObjective.CreateNew();
        o.Talk(StoryOpeningIds.NeighbourNpcId);
        o.Talk(StoryOpeningIds.BlockGuardNpcId);
        o.UseLocker();
        Game g = new(o);
        g.Planning.Choose(StoryEscapeIds.ExploreChoiceId);
        g.Planning.RecordRoundWatched();
        g.Planning.Talk(StoryOpeningIds.NeighbourNpcId);
        g.Barter.Store(StoryOpeningIds.PhotoItemId);
        g.Barter.Collect(StoryBarterIds.BunkInteractionId);
        g.Barter.Collect(StoryBarterIds.CounterInteractionId);
        g.Barter.Trade(StoryBarterIds.GateGuardKnownFlag);
        g.Barter.Trade(diversion ? StoryBarterIds.DiversionOwedFlag : StoryBarterIds.ShimTradedFlag);
        return g;
    }

    private void StoryOutcome()
    {
        Game early = new(StoryOpeningObjective.CreateNew());
        Check("Before STORY4 is finished Dray has nothing to say and no result can be recorded", !early.Brawl.IsUnlocked && early.Brawl.BeginConversation(Dray) == null && early.Brawl.TargetId == null
            && early.Brawl.RecordOutcome(true) == default && early.Brawl.Choose(StoryBrawlIds.FightChoiceId) == default && early.Progress.Revision == 0);
        foreach (bool diversion in new[] { false, true })
        {
            Game g = AfterStory4(diversion);
            string path = diversion ? "diversion" : "shim";
            StoryChoicePrompt? prompt = g.Brawl.BeginConversation(Dray);
            Check($"After STORY4 ({path}) Dray confronts Adam: fight or walk away", g.Barter.IsComplete && g.Brawl.IsUnlocked && !g.Brawl.IsComplete && g.Brawl.TargetId == Dray && prompt?.Choices.Count == 2 && prompt.Choices.All(c => StoryBrawl.OwnsChoice(c.Id) && !StoryBarter.OwnsChoice(c.Id)), prompt?.Line ?? "none");
            int revision = g.Progress.Revision;
            StoryInteractionResult leave = g.Brawl.Choose(StoryBrawlIds.LeaveChoiceId);
            Check($"Walking away ({path}) changes nothing and he can be faced later", !string.IsNullOrEmpty(leave.Line) && !leave.ProgressChanged && g.Progress.Revision == revision && g.Brawl.BeginConversation(Dray) != null);
            Check($"Only a finished fight records anything ({path})", !g.Brawl.Choose(StoryBrawlIds.FightChoiceId).ProgressChanged && g.Progress.Revision == revision && !g.Brawl.IsComplete);

            string items = g.Items;
            string flags = string.Join(",", g.Progress.ToData().Flags.Where(f => !f.StartsWith("story5.", StringComparison.Ordinal)));
            StoryInteractionResult lost = g.Brawl.RecordOutcome(false);
            Check($"Losing ({path}) finishes the objective: it can never block the campaign", lost.ObjectiveCompleted && g.Brawl.IsComplete && g.Brawl.HasLost && !g.Brawl.HasWon, lost.Line);
            revision = g.Progress.Revision;
            for (int i = 0; i < 25; i++) if (g.Brawl.RecordOutcome(false).ProgressChanged) revision = -1;
            Check($"Losing 25 more times ({path}) changes nothing further", g.Progress.Revision == revision);
            Check($"A rematch is still offered ({path})", g.Brawl.BeginConversation(Dray)?.Choices.Count == 2);
            StoryInteractionResult win = g.Brawl.RecordOutcome(true);
            Check($"A later win is remembered next to the loss, without completing twice ({path})", win.ProgressChanged && !win.ObjectiveCompleted && g.Brawl.HasWon && g.Brawl.HasLost);
            Check($"Items, locker, earlier flags and the barter choice are untouched ({path})", g.Items == items && flags == string.Join(",", g.Progress.ToData().Flags.Where(f => !f.StartsWith("story5.", StringComparison.Ordinal)))
                && g.Progress.HasFlag(StoryBarterIds.DiversionOwedFlag) == diversion && g.Progress.HasFlag(StoryBarterIds.ShimTradedFlag) != diversion && g.Barter.Stored.Contains(StoryOpeningIds.PhotoItemId), items);
        }

        string[] people = { StoryOpeningIds.NeighbourNpcId, StoryOpeningIds.GossipNpcId, StoryOpeningIds.BlockGuardNpcId, StoryOpeningIds.WardenNpcId };
        Game a = AfterStory4(), b = AfterStory4();
        Check("Nobody talks about a fight that has not happened", people.All(p => a.Brawl.Talk(p) == null));
        a.Brawl.RecordOutcome(true);
        b.Brawl.RecordOutcome(false);
        List<string> wins = people.Select(p => a.Brawl.Talk(p)?.Line ?? string.Empty).ToList(), losses = people.Select(p => b.Brawl.Talk(p)?.Line ?? string.Empty).ToList();
        Check("Kell, Vasko, Reyes and Hollis each acknowledge a win and a loss differently", wins.Concat(losses).All(l => l.Length > 0) && wins.Concat(losses).Distinct().Count() == 8);
        Check("They say it once, then go back to ordinary conversation", people.All(p => a.Brawl.Talk(p) == null));
        a.Brawl.ResetTransientState();
        Check("On the next visit they mention it again", people.All(p => a.Brawl.Talk(p) != null));
        b.Brawl.RecordOutcome(true);
        Check("A first win after a loss is news", people.All(p => b.Brawl.Talk(p)?.Line is { } l && wins.Contains(l)));
        Check("Dray remembers how it went", new[] { AfterStory4(), a, new Func<Game>(() => { Game g = AfterStory4(); g.Brawl.RecordOutcome(false); return g; })() }.Select(g => g.Brawl.BeginConversation(Dray)!.Line).Distinct().Count() == 3);
    }

    private void Persistence(string temp)
    {
        string path = Path.Combine(temp, "story_save.json");
        File.WriteAllText(path, Story4CompletedSave);
        var four = Load(path);
        Check("A finished STORY4 save loads without repair and opens the confrontation", four.Status == StoryProgressLoadStatus.Loaded && four.Warnings.Count == 0 && four.Game.Barter.IsComplete && four.Game.Brawl.IsUnlocked && !four.Game.Brawl.IsComplete, string.Join("; ", four.Warnings));
        string items = four.Game.Items;
        foreach (bool won in new[] { false, true })
        {
            File.WriteAllText(path, Story4CompletedSave);
            Game g = Load(path).Game;
            g.Brawl.RecordOutcome(won);
            StoryProgressData data = g.Progress.ToData();
            bool saved = new StoryProgressStore(path).TrySave(data, out string failure);
            var again = Load(path);
            Check($"A {(won ? "win" : "loss")} survives save and reload with everything else", saved && again.Warnings.Count == 0 && again.Game.Brawl.IsComplete && again.Game.Brawl.HasWon == won && again.Game.Brawl.HasLost == !won && again.Game.Items == items
                && again.Game.Barter.IsComplete && again.Game.Planning.IsComplete && again.Game.Progress.Revision == 0, failure);
            Check("The schema version is unchanged", data.SchemaVersion == 1);
            Check("The outcome cannot complete the objective again after a reload", !again.Game.Brawl.RecordOutcome(won).ProgressChanged);
        }
        List<string> warnings = new();
        StoryProgressData edited = AfterStory4().Progress.ToData();
        edited.Flags.Add(StoryBrawlIds.WonFlag);
        Game repaired = new(StoryOpeningObjective.FromData(edited, warnings));
        Check("A recorded result without the completed objective is repaired", repaired.Brawl.IsComplete && warnings.Count == 1, string.Join("; ", warnings));
        Check("The open-world save model has no combat data", typeof(SaveGameData).GetProperties().All(p => !p.Name.Contains("Brawl", StringComparison.OrdinalIgnoreCase) && !p.Name.Contains("Melee", StringComparison.OrdinalIgnoreCase)));
    }

    private void ExistingStory(string temp)
    {
        string root = Path.Combine(temp, "no-characters");
        Directory.CreateDirectory(root);
        using Arena arena = new(root, 1);
        List<StoryInteractionResult> results = new();
        StoryChoicePrompt? prompt = null;
        List<StationInteraction> Build(Game g) => StoryOpeningInteractions.Build(arena.Scene.BuildInteractions(_ => { }), arena.Population.Characters, g.Progress, results.Add,
            new StoryPlanningHooks(g.Planning, p => prompt = p, _ => { }, () => { }, g.Barter, g.Brawl));
        Game early = new(StoryOpeningObjective.CreateNew()), ready = AfterStory4();
        List<StationInteraction> before = Build(early), after = Build(ready);
        Check("Dray is an ordinary background prisoner until STORY4 is finished", before.All(i => i.Id != Dray) && after.Count(i => i.Id == Dray) == 1 && StoryOpeningObjective.InteractiveNpcNames.Count == 4 && !StoryOpeningObjective.IsInteractive(Dray));
        Vector3 stand = new(-0.8f, 0, 36.7f);
        Vector3 look = arena.Dray.Position - stand;
        Check("Standing in front of him and looking at him selects him", StoryInteractionTargeting.FindTarget(after, stand, Vector3.Normalize(look))?.Id == Dray);
        after.Single(i => i.Id == Dray).Action();
        Check("Talking to him opens the choice", prompt?.Speaker == "Dray" && results.Count == 0);
        prompt = null;

        void Talk(string id) => after.Single(i => i.Id == id).Action();
        Talk(StoryOpeningIds.NeighbourNpcId);
        string ordinary = results[^1].Line;
        ready.Brawl.RecordOutcome(false);
        Talk(StoryOpeningIds.NeighbourNpcId);
        string about = results[^1].Line;
        Talk(StoryOpeningIds.NeighbourNpcId);
        Check("Kell mentions the fight, then his STORY4 lines continue", ordinary.Length > 0 && about.Contains("Dray") && !results[^1].Line.Contains("Dray") && results[^1].Speaker == "Kell", results[^1].Line);
        foreach (string id in new[] { StoryOpeningIds.GossipNpcId, StoryOpeningIds.BlockGuardNpcId, StoryOpeningIds.WardenNpcId }) { Talk(id); Talk(id); }
        Check("Vasko, Reyes and Hollis also go on as before", results.Skip(results.Count - 6).All(r => !string.IsNullOrEmpty(r.Line)) && prompt == null);
        after.Single(i => i.Id == StoryOpeningIds.LockerInteractionId).Action();
        Check("The locker still opens as storage", prompt?.Choices.Any(c => c.Id.StartsWith(StoryBarterIds.TakeChoicePrefix, StringComparison.Ordinal)) == true);
        Check("Both patrols still run and guard shift changes are not part of this phase", arena.Population.Patrols.Count == 2);

        // Ordinary movement: the additions are neutral unless a fight uses them.
        PlayerCharacter adam = arena.Adam;
        Check("Outside a fight the speed scale is neutral", adam.SpeedScale == 1.0f);
        adam.Teleport(new Vector3(-4.0f, 0, 12.0f), 0);
        for (int i = 0; i < 50; i++) adam.Displace(new Vector3(-0.1f, 0, 0));
        Check("A push cannot move Adam through a wall", arena.Scene.AreaAt(adam.Position)?.Id == DetentionFacilityScene.AdamCellAreaId && !arena.Scene.Geometry.OverlapsSolid(adam.Position, CapsuleControllerMath.Radius - 0.02f, CapsuleControllerMath.StandingHeight, out _));
        adam.ResetToSpawn();
        Check("Adam recovers in his own cell, clear of everyone", arena.Scene.AreaAt(adam.Position)?.Id == DetentionFacilityScene.AdamCellAreaId && !arena.Scene.OverlapsCharacter(adam.Position, CapsuleControllerMath.Radius, out _));
        StoryLaunchOptions options = StoryLaunchOptions.Parse(new[] { "--story5-smoke" });
        Check("--story5-smoke runs only this suite", options.RunStory5Smoke && !options.RunStory4Smoke && !options.EnterDetentionAtStartup && !StoryLaunchOptions.None.RunStory5Smoke);
    }
}
