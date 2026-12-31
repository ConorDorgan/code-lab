using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Xunit;
using Xunit.Abstractions;

namespace FootRace.Tests
{
    public class MouseSteadyTests
    {
        private readonly ITestOutputHelper _out;
        public MouseSteadyTests(ITestOutputHelper output) => _out = output;

        /// <summary>A hand sweeping back and forth, in counts.</summary>
        private static double Hand(double t) => 900 * Math.Sin(t * 2.1) / 2.1 + 100 * Math.Sin(t * 5);

        /// <summary>How unevenly the view turns, against the hand itself, and how long it waits at the end.</summary>
        private (double Uneven, float Wait, double Lost) Play(double every, double jitter, double least, double most, MouseSteady.How how)
        {
            var luck = new Random(3);
            var mouse = new MouseSteady();
            double t = 0, next = every, seen = 0, sent = 0, view = 0, sum = 0;
            int n = 0;
            float wait = 0;
            while (t < 20)
            {
                double dt = least + (most - least) * luck.NextDouble();
                t += dt;
                double moved = 0;
                for (; next <= t; next += every * (1 + jitter * (luck.NextDouble() * 2 - 1)))
                {
                    double now = Math.Round(Hand(next));
                    moved += now - seen;
                    seen = now;
                }
                sent += moved;
                double turned = mouse.Step(new Vector2((float)moved, 0), (float)dt, how).X, late = mouse.Wait + every / 2;
                view += turned;
                if (t < 2) continue;
                sum += Math.Pow((turned - (Hand(t - late) - Hand(t - dt - late))) / dt, 2);
                wait += mouse.Wait;
                n++;
            }
            for (int i = 0; i < 60; i++) view += mouse.Step(Vector2.Zero, 1 / 60f, how).X;
            _out.WriteLine($"{how}: uneven {Math.Sqrt(sum / n):0} counts a second, waits {1000 * wait / n:0.0} ms");
            return (Math.Sqrt(sum / n), wait / n, Math.Abs(view - sent));
        }

        [Fact]
        public void A_bluetooth_mouse_turns_the_view_evenly()
        {
            var raw = Play(0.0105, 0.35, 0.013, 0.0185, MouseSteady.How.Off);
            var steady = Play(0.0105, 0.35, 0.013, 0.0185, MouseSteady.How.Auto);
            Assert.True(steady.Uneven < raw.Uneven * 0.5, $"{steady.Uneven} from {raw.Uneven}");
            Assert.InRange(steady.Wait, 0.01f, 0.03f);
        }

        [Fact]
        public void A_gaming_mouse_is_hardly_held_back() => Assert.True(Play(0.001, 0.1, 0.0065, 0.0074, MouseSteady.How.Auto).Wait < 0.006f);

        [Theory, InlineData(MouseSteady.How.Off), InlineData(MouseSteady.How.Auto), InlineData(MouseSteady.How.Strong)]
        public void No_movement_is_lost_or_added(MouseSteady.How how) => Assert.True(Play(0.0105, 0.35, 0.007, 0.03, how).Lost < 0.1);

        [Fact]
        public void Off_is_exactly_what_the_mouse_says()
        {
            var mouse = new MouseSteady();
            Assert.Equal(new Vector2(7, -3), mouse.Step(new Vector2(7, -3), 0.016f, MouseSteady.How.Off));
        }
    }
}
