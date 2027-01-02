using System;
using FootRace.Core;
using UnityEngine;

namespace FootRace
{
    /// <summary>
    /// What a course's machines sound like for as long as they're near: saws, fans, beams, belts, rolling boulders, and the lava far below.
    /// Each kind is heard once, from wherever it's loudest, so a row of ten saws is no noisier than the nearest. What strikes is in Race.TrapSounds.
    /// </summary>
    public static class HazardLoops
    {
        private const float Saw = 18, Fan = 20, Beam = 9, Boulder = 26, Belt = 10, LavaFar = 26; // metres they're heard from

        public static void Hear(Sounds sounds, CourseRun run, Vector3 ear)
        {
            double now = run.Time;
            foreach (var b in run.Blocks)
            {
                if (Math.Abs(b.Z - ear.z) > b.Length / 2 + Boulder || b.Gone > 0) continue;
                var middle = new Vector3((float)b.X, (float)b.Y, (float)b.Z);
                if (b.Kind == PlatformKind.Fan) sounds.Near("loop_fan", middle + Vector3.left * (b.Plan.Width / 2), Fan);
                if (b.Is != null && b.Is.Kind == TrapKind.Belt)
                {
                    var on = ear - middle;
                    sounds.Near("loop_belt", middle + new Vector3(Mathf.Clamp(on.x, -b.Plan.Width / 2, b.Plan.Width / 2), 0, Mathf.Clamp(on.z, -b.Plan.Length / 2, b.Plan.Length / 2)), Belt);
                }
                foreach (var t in b.Dangers)
                    switch (t.Kind)
                    {
                        case TrapKind.Saw: sounds.Near("loop_saw", middle + CourseView.ToUnity(Traps.SlidesTo(t, now)), Saw); break;
                        case TrapKind.Laser:
                            var beam = middle + CourseView.ToUnity(Traps.SlidesTo(t, now));
                            beam.x = Mathf.Clamp(ear.x, beam.x - t.A / 2, beam.x + t.A / 2);
                            sounds.Near("loop_laser", beam, Beam);
                            break;
                        case TrapKind.Boulder:
                            foreach (var ball in Traps.Balls(t, now)) sounds.Near("loop_boulder", middle + CourseView.ToUnity(ball), Boulder);
                            break;
                    }
            }
            sounds.Near("loop_lava", new Vector3(ear.x, (float)run.Lava.Height(ear.z), ear.z), LavaFar);
        }
    }
}
