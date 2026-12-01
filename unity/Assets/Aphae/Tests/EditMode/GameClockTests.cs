using Aphae.Core;
using NUnit.Framework;

namespace Aphae.Tests
{
    public class GameClockTests
    {
        [Test]
        public void StartsAtEightOnDayOne()
        {
            var clock = new GameClock();
            Assert.AreEqual("08:00", clock.TimeString);
            Assert.AreEqual(1, clock.Day);
            Assert.AreEqual(1f, clock.CurrentSpeed);
        }

        [Test]
        public void OneRealSecondIsOneGameMinuteAtNormalSpeed()
        {
            var clock = new GameClock();
            int ticks = 0;
            clock.TimeTick += _ => ticks++;
            for (int i = 0; i < 60 * 60 + 30; i++)
                clock.Advance(1f / 60f); // 60.5 real seconds in 60 fps frames
            Assert.AreEqual(60, ticks);
            Assert.AreEqual("09:00", clock.TimeString);
        }

        [Test]
        public void SpeedMultipliesAndPauseStops()
        {
            var clock = new GameClock();
            clock.SetSpeed(3);
            Assert.AreEqual(30, clock.Advance(10f));
            clock.SetSpeed(0);
            Assert.IsTrue(clock.IsPaused);
            Assert.AreEqual(0, clock.Advance(10f));
            Assert.AreEqual("08:30", clock.TimeString);
        }

        [Test]
        public void SpeedIsClampedAndReportsPauseAndResume()
        {
            var clock = new GameClock();
            int paused = 0, resumed = 0, changed = 0;
            clock.Paused += () => paused++;
            clock.Resumed += () => resumed++;
            clock.SpeedChanged += _ => changed++;

            clock.SetSpeed(99);
            Assert.AreEqual(3, clock.SpeedIndex);
            clock.IncreaseSpeed(); // already at the top: no event
            clock.TogglePause();
            clock.TogglePause();
            Assert.AreEqual(1, clock.SpeedIndex);
            Assert.AreEqual(3, changed);
            Assert.AreEqual(1, paused);
            Assert.AreEqual(1, resumed);
        }

        [Test]
        public void MidnightRollsTheDayOnce()
        {
            var clock = new GameClock();
            int dayEvents = 0, lastDay = 0;
            clock.DayChanged += d => { dayEvents++; lastDay = d; };
            clock.Advance(16f * 60f); // 08:00 -> 24:00
            Assert.AreEqual(1, dayEvents);
            Assert.AreEqual(2, lastDay);
            Assert.AreEqual("00:00", clock.TimeString);
        }

        [Test]
        public void TheTimeOfDayCanBeSetWithoutChangingTheDay()
        {
            var clock = new GameClock();
            int ticks = 0;
            clock.TimeTick += _ => ticks++;
            clock.SetTimeOfDay(20, 30);
            Assert.AreEqual("20:30", clock.TimeString);
            Assert.AreEqual(1, clock.Day);
            Assert.AreEqual(0, ticks);
        }

        [Test]
        public void SimulationTickDrivesTheClock()
        {
            var sim = new Simulation(7);
            sim.Tick(5f);
            Assert.AreEqual("08:05", sim.Clock.TimeString);
        }
    }
}
