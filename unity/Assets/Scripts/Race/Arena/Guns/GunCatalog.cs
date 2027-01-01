using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace FootRace
{
    /// <summary>Every gun in the arena. docs/ARENA_GUNS.md says what each is for and how fast it wins.</summary>
    public static class GunCatalog
    {
        public static readonly IReadOnlyList<GunDef> All = new[]
        {
            // ---------- Pistols ----------
            new GunDef
            {
                Id = "peashooter", Name = "Peashooter", Blurb = "As fast as your finger. Dead straight, if you keep your cool.",
                Kind = GunKind.Pistol, Mode = FireMode.Single, Rate = 7.5f, Magazine = 14, ReloadTime = 1.1f,
                Damage = 18, HeadShare = 1.7f, FallStart = 16, FallEnd = 38, FallShare = 0.6f, Push = 0.5f,
                HipSpread = 2, MoveSpread = 1.8f, AirSpread = 3, Bloom = 0.55f, MostBloom = 3, BloomSettle = 5,
                Pattern = Path(0.9f, 0, 1.7f, 0.25f, 2.4f, -0.1f, 3, 0.3f), KickLoop = 2, KickSettle = 14,
                MoveShare = 1.05f, TwoHanded = false, Shove = 0.7f, Colour = "#9be34a", ShotSound = "gun_peashooter",
            },
            new GunDef
            {
                Id = "grandad", Name = "Grandad", Blurb = "A huge old revolver. Two will do. He kicks like a mule.",
                Kind = GunKind.Pistol, Mode = FireMode.Single, Rate = 1.75f, Magazine = 6, ReloadTime = 0.34f, ReloadEach = true, Reload = ReloadStyle.Cylinder,
                Damage = 52, HeadShare = 2, FallStart = 24, FallEnd = 50, FallShare = 0.55f, Push = 2.5f, Lift = 0.6f,
                HipSpread = 2.4f, MoveSpread = 2.2f, AirSpread = 4, Bloom = 3, MostBloom = 4, BloomSettle = 8,
                Pattern = Path(6.5f, 1.2f), KickSettle = 8, AimKick = 0.85f, Zoom = 1.5f,
                TwoHanded = false, Shells = false, Shove = 2, Colour = "#ffb23c", ShotSound = "gun_grandad", ReloadSound = "gun_shell",
            },
            new GunDef
            {
                Id = "chatterbox", Name = "Chatterbox", Blurb = "Three at a time and it can't shut up. Best nose to nose.",
                Kind = GunKind.Pistol, Mode = FireMode.Burst, Rate = 3.1f, BurstCount = 3, BurstRate = 20, Magazine = 21, ReloadTime = 1.3f,
                Damage = 15, HeadShare = 1.5f, FallStart = 10, FallEnd = 26, FallShare = 0.45f, Push = 0.5f,
                HipSpread = 2.6f, MoveSpread = 1.6f, AirSpread = 2.6f, Bloom = 0.4f, MostBloom = 2, BloomSettle = 7,
                Pattern = Path(0.9f, 0.5f, 2, 1.1f, 3.3f, 1.9f, 3, 1, 3.4f, 1.8f, 4, 2.5f), KickLoop = 3, KickSettle = 11,
                MoveShare = 1.05f, TwoHanded = false, Shove = 0.6f, Colour = "#ff7bac", ShotSound = "gun_chatterbox",
            },
            new GunDef
            {
                Id = "bank_shot", Name = "Bank Shot", Blurb = "Rubber balls that hit harder after every bounce. Shoot the wall, not the man.",
                Kind = GunKind.Pistol, Mode = FireMode.Single, Rate = 3.2f, Magazine = 8, ReloadTime = 1.4f, Reload = ReloadStyle.Hopper,
                Damage = 30, HeadShare = 1.4f, FallStart = 100, FallEnd = 101, FallShare = 1, Push = 3,
                Speed = 46, Gravity = 5, Thick = 0.09f, Life = 2.6f, Bounces = 5, BounceKeep = 0.92f, BounceGain = 0.35f,
                HipSpread = 1.6f, MoveSpread = 1.6f, AirSpread = 2.6f, Bloom = 0.5f, MostBloom = 2,
                Pattern = Path(1.5f, -0.6f, 2.4f, 0.5f), KickLoop = 2, KickSettle = 10,
                Carry = new Vector3(0.15f, -0.25f, 0.6f),
                TwoHanded = false, Shells = false, Colour = "#ff4f8b", BoltSize = 0.17f, ShotSound = "gun_bank_shot", ReloadSound = "gun_hopper",
            },

            // ---------- Small and quick ----------
            new GunDef
            {
                Id = "sewing_machine", Name = "Sewing Machine", Blurb = "Fifteen stitches a second. Hems anyone in, up close.",
                Kind = GunKind.Smg, Mode = FireMode.Automatic, Rate = 15, Magazine = 38, ReloadTime = 1.5f,
                Damage = 10, HeadShare = 1.4f, FallStart = 11, FallEnd = 28, FallShare = 0.4f, Push = 0.3f,
                HipSpread = 2.4f, MoveSpread = 1.4f, AirSpread = 2.4f, Bloom = 0.13f, MostBloom = 1.8f, BloomSettle = 7,
                Pattern = Path(0.3f, 0, 0.6f, 0.1f, 1, 0.25f, 1.4f, 0.5f, 1.7f, 0.9f, 1.9f, 1.3f, 2.1f, 1, 2.2f, 0.5f, 2.3f, 0, 2.2f, -0.5f, 2.1f, -0.9f), KickLoop = 6,
                Carry = new Vector3(0.15f, -0.225f, 0.46f),
                KickSettle = 10, MoveShare = 1.04f, Shove = 0.35f, Colour = "#4fe0ff", ShotSound = "gun_sewing_machine",
            },
            new GunDef
            {
                Id = "stapler", Name = "Office Stapler", Blurb = "Staples you can see coming, so lead them. Leaves a mess on the wall.",
                Kind = GunKind.Smg, Mode = FireMode.Automatic, Rate = 9, Magazine = 30, ReloadTime = 1.7f,
                Damage = 15, HeadShare = 1.6f, FallStart = 30, FallEnd = 60, FallShare = 0.8f, Push = 0.6f,
                Speed = 72, Gravity = 7, Thick = 0.06f, Life = 1.6f, StickTime = 1.8f,
                HipSpread = 2, MoveSpread = 1.4f, AirSpread = 2.2f, Bloom = 0.1f, MostBloom = 1,
                Pattern = Path(0.2f, 0, 0.3f, -0.2f, 0.5f, 0.2f, 0.6f, -0.2f), KickLoop = 2, KickSettle = 12,
                Shells = false, Flash = false, Shove = 0.5f, Colour = "#e8eef5", Bolt = "shot_staple", ShotSound = "gun_stapler",
            },

            // ---------- Rifles ----------
            new GunDef
            {
                Id = "foreman", Name = "The Foreman", Blurb = "Hard hat, hard hitter. Climbs straight up, then leans right. Learn it.",
                Kind = GunKind.Rifle, Mode = FireMode.Automatic, Rate = 9.5f, Magazine = 30, ReloadTime = 1.9f,
                Damage = 16, HeadShare = 1.6f, FallStart = 26, FallEnd = 55, FallShare = 0.65f, Push = 0.5f,
                HipSpread = 2.8f, MoveSpread = 2.6f, AirSpread = 4, Bloom = 0.16f, MostBloom = 1.5f, BloomSettle = 5,
                Pattern = Path(0.6f, 0, 1.3f, 0.05f, 2.1f, -0.05f, 2.9f, -0.2f, 3.6f, -0.1f, 4.2f, 0.3f, 4.6f, 0.9f, 4.9f, 1.5f, 5, 2.1f, 5.1f, 1.6f, 5, 0.9f, 5.1f, 0.2f), KickLoop = 5,
                Carry = new Vector3(0.15f, -0.2f, 0.465f),
                KickSettle = 8, Zoom = 1.5f, MoveShare = 0.97f, Shove = 0.8f, Colour = "#ff9a3d", ShotSound = "gun_foreman",
            },
            new GunDef
            {
                Id = "hopscotch", Name = "Hopscotch", Blurb = "One, two, three. Tidy bursts for tidy people a long way off.",
                Kind = GunKind.Rifle, Mode = FireMode.Burst, Rate = 2.2f, BurstCount = 3, BurstRate = 16, Magazine = 24, ReloadTime = 1.7f,
                Damage = 19, HeadShare = 1.7f, FallStart = 34, FallEnd = 70, FallShare = 0.75f, Push = 0.7f,
                HipSpread = 3, MoveSpread = 2.8f, AirSpread = 4.4f, Bloom = 0.12f, MostBloom = 0.8f, BloomSettle = 4,
                Pattern = Path(0.5f, -0.2f, 1.1f, 0.2f, 1.8f, 0), KickLoop = 1, KickSettle = 12, Zoom = 1.8f, MoveShare = 0.97f,
                Carry = new Vector3(0.15f, -0.2f, 0.46f),
                Shove = 0.8f, Colour = "#6fd6ff", ShotSound = "gun_hopscotch",
            },
            new GunDef
            {
                Id = "jackhammer", Name = "Jackhammer", Blurb = "Slow, loud and rude. Every hit shoves, and so does the recoil.",
                Kind = GunKind.Rifle, Mode = FireMode.Automatic, Rate = 5, Magazine = 16, ReloadTime = 2.3f,
                Damage = 28, HeadShare = 1.4f, FallStart = 20, FallEnd = 45, FallShare = 0.6f, Push = 2.4f, Lift = 0.4f,
                HipSpread = 3, MoveSpread = 2.8f, AirSpread = 4.4f, Bloom = 0.45f, MostBloom = 2.4f, BloomSettle = 4,
                Pattern = Path(1.8f, 0.8f, 3.4f, -0.6f, 5, 1, 6.2f, -0.9f, 6.8f, 1.1f, 6.4f, -1.1f), KickLoop = 2, KickSettle = 7,
                Carry = new Vector3(0.18f, -0.23f, 0.62f),
                MoveShare = 0.9f, Shove = 1.6f, Colour = "#ffd23c", ShotSound = "gun_jackhammer",
            },

            // ---------- Shotguns ----------
            new GunDef
            {
                Id = "pipe_dream", Name = "Pipe Dream", Blurb = "Plumbing with a pump. Two good ones clear any blockage.",
                Kind = GunKind.Shotgun, Mode = FireMode.Single, Rate = 1.3f, Magazine = 6, ReloadTime = 0.42f, ReloadEach = true, Reload = ReloadStyle.Shells,
                Damage = 9, Pellets = 9, HeadShare = 1.25f, FallStart = 8, FallEnd = 22, FallShare = 0.25f, Range = 45, Push = 4, Lift = 0.8f,
                HipSpread = 4.2f, AimSpread = 2.7f, MoveSpread = 0.8f, AirSpread = 1.4f, Bloom = 0, MostBloom = 0,
                Pattern = Path(4.2f, -0.8f), KickSettle = 7, Zoom = 1.2f, Shove = 1.7f, Colour = "#ff8a3d",
                Carry = new Vector3(0.15f, -0.2f, 0.48f),
                ShotSound = "gun_pipe_dream", ReloadSound = "gun_shell", ReadySound = "gun_pump",
            },
            new GunDef
            {
                Id = "terrible_twins", Name = "Terrible Twins", Blurb = "Two barrels, two chances. Point down and pull to fly.",
                Kind = GunKind.Shotgun, Mode = FireMode.Single, Rate = 4, Magazine = 2, ReloadTime = 1.7f, Reload = ReloadStyle.Break,
                Damage = 8, Pellets = 14, HeadShare = 1, FallStart = 4.5f, FallEnd = 14, FallShare = 0.15f, Range = 30, Push = 4.9f, Lift = 1.5f, Kickback = 4.8f,
                HipSpread = 6.5f, AimSpread = 5.5f, MoveSpread = 0.6f, AirSpread = 1, Bloom = 0, MostBloom = 0,
                Pattern = Path(6, 2.2f, 10, -1.5f), KickSettle = 6, Zoom = 1.1f, MoveShare = 1.03f, Shove = 2.4f, Colour = "#ff5a3c",
                Shells = false, ShotSound = "gun_terrible_twins", ReloadSound = "gun_break",
            },

            // ---------- From a long way off ----------
            new GunDef
            {
                Id = "long_goodbye", Name = "Long Goodbye", Blurb = "One to the head says it all. Useless from the hip.",
                Kind = GunKind.Sniper, Mode = FireMode.Single, Rate = 0.8f, Magazine = 4, ReloadTime = 2.4f,
                Damage = 75, HeadShare = 2, FallStart = 100, FallEnd = 101, FallShare = 1, Range = 220, Push = 4, Lift = 0.5f,
                HipSpread = 7, MoveSpread = 3, AirSpread = 6, Bloom = 0, MostBloom = 0,
                Pattern = Path(7.5f, -1), KickSettle = 5, AimKick = 0.6f, Zoom = 4.5f, Scope = true, MoveShare = 0.88f, Shove = 2.2f, Colour = "#c9a2ff",
                Carry = new Vector3(0.15f, -0.21f, 0.51f),
                ShotSound = "gun_long_goodbye", ReadySound = "gun_bolt",
            },
            new GunDef
            {
                Id = "woodpecker", Name = "Woodpecker", Blurb = "Peck, peck, peck. A quick, crisp rifle for steady hands.",
                Kind = GunKind.Sniper, Mode = FireMode.Single, Rate = 3.6f, Magazine = 10, ReloadTime = 1.8f,
                Damage = 35, HeadShare = 1.6f, FallStart = 45, FallEnd = 90, FallShare = 0.8f, Range = 180, Push = 1.2f,
                HipSpread = 3.2f, MoveSpread = 3, AirSpread = 4.6f, Bloom = 0.9f, MostBloom = 2.5f, BloomSettle = 4.5f,
                Pattern = Path(1.9f, 0.5f, 3.2f, -0.3f, 4, 0.4f), KickLoop = 2, KickSettle = 11, Zoom = 2.4f, MoveShare = 0.95f, Shove = 1.1f,
                Carry = new Vector3(0.15f, -0.2f, 0.5f),
                Colour = "#ff5a4f", ShotSound = "gun_woodpecker",
            },

            // ---------- Things that go off ----------
            new GunDef
            {
                Id = "special_delivery", Name = "Special Delivery", Blurb = "First-class rockets. Sign for one at your own feet to jump the queue.",
                Kind = GunKind.Launcher, Mode = FireMode.Single, Rate = 1.1f, Magazine = 3, ReloadTime = 0.85f, ReloadEach = true, Reload = ReloadStyle.Shells,
                Damage = 85, HeadShare = 1, FallStart = 40, FallEnd = 41, FallShare = 1, Push = 12, Lift = 3,
                Speed = 30, Thick = 0.12f, Life = 4, BlastRadius = 4, SelfShare = 0.35f,
                HipSpread = 1.2f, MoveSpread = 1.2f, AirSpread = 1.6f, Bloom = 0, MostBloom = 0,
                Pattern = Path(3.5f, 1), KickSettle = 6, MoveShare = 0.92f, Shells = false, Shove = 2, Colour = "#ff6a2b", Bolt = "shot_rocket",
                Carry = new Vector3(0.2f, -0.29f, 0.66f),
                ShotSound = "gun_special_delivery", ReloadSound = "gun_rocket_in",
            },
            new GunDef
            {
                Id = "pinball", Name = "Pinball", Blurb = "Lobs bombs that boing round corners. They go off when they've had enough.",
                Kind = GunKind.Launcher, Mode = FireMode.Single, Rate = 2.4f, Magazine = 6, ReloadTime = 2.4f, Reload = ReloadStyle.Cylinder,
                Damage = 58, HeadShare = 1, FallStart = 30, FallEnd = 31, FallShare = 1, Push = 8, Lift = 2.5f,
                Speed = 25, Gravity = 17, Thick = 0.14f, Life = 1.7f, Bounces = 3, BounceKeep = 0.62f, BlastRadius = 3.2f, SelfShare = 0.4f,
                HipSpread = 1.4f, MoveSpread = 1.2f, AirSpread = 1.6f, Bloom = 0.4f, MostBloom = 1.5f,
                Pattern = Path(2.6f, 0.9f, 4, -0.7f), KickLoop = 2, KickSettle = 8, MoveShare = 0.95f, Shells = false, Shove = 1.5f, Colour = "#5fd04a", Bolt = "shot_pinball",
                Carry = new Vector3(0.16f, -0.21f, 0.45f),
                ShotSound = "gun_pinball",
            },

            // ---------- Heavy ----------
            new GunDef
            {
                Id = "coffee_grinder", Name = "Coffee Grinder", Blurb = "Takes a moment to wake up. Then nobody sleeps. Aim to keep it turning.",
                Kind = GunKind.Heavy, Mode = FireMode.Automatic, Rate = 20, SpinUp = 0.7f, Magazine = 120, ReloadTime = 3.4f, Reload = ReloadStyle.Hopper,
                Damage = 8, HeadShare = 1.25f, FallStart = 18, FallEnd = 45, FallShare = 0.5f, Push = 0.5f,
                HipSpread = 3.4f, MoveSpread = 1.6f, AirSpread = 3, Bloom = -0.06f, MostBloom = 1.6f, BloomSettle = 2,
                Pattern = Path(0.2f, 0.1f, 0.4f, -0.1f, 0.6f, 0.2f, 0.8f, -0.2f, 1, 0.3f, 0.9f, -0.3f), KickLoop = 2, KickSettle = 9,
                Carry = new Vector3(0.2f, -0.35f, 0.74f),
                Zoom = 1.15f, MoveShare = 0.72f, Shove = 0.3f, Colour = "#ffb45a", ShotSound = "gun_coffee_grinder", ReloadSound = "gun_hopper",
            },

            // ---------- Odd ----------
            new GunDef
            {
                Id = "kettle", Name = "The Kettle", Blurb = "Hold to boil, let go to pour. Nobody shrugs off a full one.",
                Kind = GunKind.Odd, Mode = FireMode.Charge, Rate = 2.5f, ChargeTime = 1, LeastCharge = 0.2f, Magazine = 8, ReloadTime = 1.6f, Reload = ReloadStyle.Hopper,
                Damage = 100, HeadShare = 1.3f, FallStart = 24, FallEnd = 55, FallShare = 0.7f, Push = 4.5f, Lift = 1, Thick = 0.08f,
                HipSpread = 1.8f, MoveSpread = 1.8f, AirSpread = 2.8f, Bloom = 0.5f, MostBloom = 1,
                Pattern = Path(4, 0), KickSettle = 7, Zoom = 1.6f, MoveShare = 0.95f, Shells = false, Shove = 1.5f, Colour = "#7df0ff",
                Carry = new Vector3(0.18f, -0.25f, 0.66f),
                ShotSound = "gun_kettle", ReloadSound = "gun_pour",
            },
            new GunDef
            {
                Id = "disc_jockey", Name = "Disc Jockey", Blurb = "Records that never fall and won't stop bouncing. Mind your own neck.",
                Kind = GunKind.Odd, Mode = FireMode.Single, Rate = 2.7f, Magazine = 7, ReloadTime = 1.6f,
                Damage = 36, HeadShare = 1.8f, FallStart = 100, FallEnd = 101, FallShare = 1, Push = 2,
                Speed = 40, Thick = 0.16f, Life = 3.2f, Bounces = 6, BounceKeep = 1, BounceGain = 0.1f,
                HipSpread = 1, MoveSpread = 1, AirSpread = 1.4f, Bloom = 0, MostBloom = 0,
                Pattern = Path(0.8f, 1.6f, 0.9f, -1.6f), KickLoop = 2, KickSettle = 11, Shells = false, Flash = false, Shove = 0.9f, Colour = "#c86bff", Bolt = "shot_disc",
                Carry = new Vector3(0.17f, -0.23f, 0.5f),
                ShotSound = "gun_disc_jockey",
            },
            new GunDef
            {
                Id = "bubble_trouble", Name = "Bubble Trouble", Blurb = "Slow, wobbly and full of soap. Fill a doorway and wait.",
                Kind = GunKind.Odd, Mode = FireMode.Automatic, Rate = 6, Magazine = 24, ReloadTime = 1.5f, Reload = ReloadStyle.Shake,
                Damage = 24, HeadShare = 1, FallStart = 12, FallEnd = 13, FallShare = 1, Push = 1.8f, Lift = 1.8f,
                Speed = 19, Gravity = -0.7f, Drag = 1.5f, Thick = 0.22f, Life = 3, Bounces = 20, BounceKeep = 0.5f, BlastRadius = 1.3f, SelfShare = 0.25f,
                HipSpread = 3.2f, MoveSpread = 1, AirSpread = 1.4f, Bloom = 0.1f, MostBloom = 1,
                Pattern = Path(0.2f, 0.3f, 0.3f, -0.3f), KickLoop = 2, KickSettle = 10, Shells = false, Flash = false, Shove = 0.35f, Colour = "#8fe8ff", BoltSize = 0.46f,
                Carry = new Vector3(0.17f, -0.26f, 0.64f),
                ShotSound = "gun_bubble_trouble", ReloadSound = "gun_pour",
            },
            new GunDef
            {
                Id = "captains_hook", Name = "Captain's Hook", Blurb = "A harpoon with a grudge. Reels them in for whatever comes next.",
                Kind = GunKind.Odd, Mode = FireMode.Single, Rate = 1.2f, Magazine = 1, ReloadTime = 1, Reload = ReloadStyle.Shells,
                Damage = 65, HeadShare = 1.6f, FallStart = 40, FallEnd = 41, FallShare = 1, Push = -11, Lift = 3.5f,
                Speed = 58, Gravity = 8, Thick = 0.1f, Life = 2, StickTime = 3,
                HipSpread = 1.4f, MoveSpread = 1.6f, AirSpread = 2.6f, Bloom = 0, MostBloom = 0,
                Pattern = Path(3.4f, -1.4f), KickSettle = 7, Zoom = 1.6f, MoveShare = 0.97f, Shells = false, Flash = false, Shove = 1.9f, Colour = "#7fe0c8", Bolt = "shot_harpoon",
                Carry = new Vector3(0.15f, -0.2f, 0.48f),
                ShotSound = "gun_captains_hook", ReloadSound = "gun_rocket_in",
            },

            // ---------- To finish with ----------
            new GunDef
            {
                Id = "wet_kipper", Name = "Wet Kipper", Blurb = "It's a fish. Being beaten with it is as embarrassing as it sounds.",
                Kind = GunKind.Melee, Mode = FireMode.Single, Rate = 2.1f, Magazine = 1, Endless = true,
                Damage = 55, HeadShare = 1, FallStart = 10, FallEnd = 11, FallShare = 1, Range = 2.6f, Thick = 0.45f, Push = 7.5f, Lift = 2.5f,
                HipSpread = 0, AimSpread = 0, MoveSpread = 0, AirSpread = 0, Bloom = 0, MostBloom = 0,
                Pattern = Path(-0.8f, -2.4f), KickSettle = 10, Zoom = 1, MoveShare = 1.12f, TwoHanded = false, Shells = false, Flash = false, Colour = "#9fc6de",
                Carry = new Vector3(0.2f, -0.25f, 0.66f),
                ShotSound = "gun_wet_kipper",
            },
        };

        /// <summary>Gun Game's order, from guns that forgive to ones that don't, and the fish last.</summary>
        public static readonly IReadOnlyList<string> Ladder = new[]
        {
            "foreman", "sewing_machine", "pipe_dream", "chatterbox", "special_delivery", "jackhammer", "stapler", "terrible_twins",
            "hopscotch", "coffee_grinder", "disc_jockey", "kettle", "woodpecker", "grandad", "bank_shot", "captains_hook", "wet_kipper",
        };

        /// <summary>What everyone can hit people with whatever gun they hold. It isn't a gun to be handed out, so it's not in All. Club has what it can look like.</summary>
        public static readonly GunDef Smacker = new GunDef
        {
            Id = "rubber_chicken", Name = "Rubber Chicken", Blurb = "Purple, floppy and very loud. Two smacks and they're out.",
            Kind = GunKind.Melee, Mode = FireMode.Single, Rate = 1.4f, Magazine = 1, Endless = true,
            Damage = 55, HeadShare = 1, FallStart = 10, FallEnd = 11, FallShare = 1, Range = 2.5f, Thick = 0.45f, Push = 8, Lift = 3,
            HipSpread = 0, AimSpread = 0, MoveSpread = 0, AirSpread = 0, Bloom = 0, MostBloom = 0,
            Zoom = 1, TwoHanded = false, Shells = false, Flash = false, Colour = "#a855f7", ShotSound = "smack_whoosh",
        };

        /// <summary>Everything a hit can have come from. A place in this list is how one is sent to other computers.</summary>
        public static readonly IReadOnlyList<GunDef> Everything = All.Append(Smacker).ToList();

        private static readonly Dictionary<string, GunDef> ById = Named();

        public static GunDef Get(string id) => ById.TryGetValue(id, out var gun) ? gun : throw new KeyNotFoundException($"There's no gun called {id}.");

        private static Dictionary<string, GunDef> Named()
        {
            foreach (var g in Everything) g.Model = g.Id;
            return Everything.ToDictionary(g => g.Id);
        }

        /// <summary>A recoil pattern from pairs of up and right.</summary>
        private static Vector2[] Path(params float[] upAndRight)
        {
            var path = new Vector2[upAndRight.Length / 2];
            for (int i = 0; i < path.Length; i++) path[i] = new Vector2(upAndRight[i * 2], upAndRight[i * 2 + 1]);
            return path;
        }
    }
}
