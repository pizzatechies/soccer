using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NUnit.Framework;
using TopCorner.Core.Match;
using TopCorner.Core.Online;

namespace TopCorner.Core.Tests
{
    public class OnlineMatchTests
    {
        static MatchSim TwoHumans(uint seed = 3) =>
            new MatchSim(new MatchConfig { AwayHuman = true, SwipeSetPieces = false, HalfLength = 120f }, seed);

        static MatchSim Played(float seconds, uint seed = 3)
        {
            var sim = TwoHumans(seed);
            var push = new MatchInput { Move = new Vector3(0, 0, 1), Sprint = true };
            int n = (int)(seconds / MatchSim.Dt);
            for (int i = 0; i < n; i++) sim.Step(push, new MatchInput { Move = new Vector3(0, 0, -1) });
            return sim;
        }

        [Test]
        public void Snapshot_IsSmallEnoughForOnePacket()
        {
            var sim = Played(20f);
            var log = new EventLog();
            for (int i = 0; i < 40; i++) log.Add(new[] { new MatchEvent(MatchEventKind.Pass, 0, 3, Vector3.One, 1f) });
            byte[] b = sim.Capture(9, log.Recent).ToBytes();
            Assert.That(b.Length, Is.LessThan(1100), "fits under a typical 1400-byte packet with headers");
        }

        [Test]
        public void Snapshot_RoundTripsWithinQuantisation()
        {
            var sim = Played(30f);
            SnapshotFrame f = sim.Capture(42, null, 3);
            byte[] b = f.ToBytes();
            SnapshotFrame g = SnapshotFrame.FromBytes(b, 0, b.Length);
            Assert.That(g, Is.Not.Null);
            Assert.That(g.Seq, Is.EqualTo(42u));
            Assert.That(g.Round, Is.EqualTo(3), "the rematch round travels with the frame");
            Assert.That(g.Phase, Is.EqualTo(sim.Phase));
            Assert.That(g.Owner, Is.EqualTo(sim.Owner));
            Assert.That(g.Clock, Is.EqualTo(sim.Clock));
            Assert.That(g.Score0, Is.EqualTo(sim.Score[0]));
            Assert.That(Vector3.Distance(g.Ball.Position, sim.Ball.State.Position), Is.LessThan(0.01f));
            for (int i = 0; i < 22; i++)
            {
                Assert.That(Vector3.Distance(g.Players[i].Pos, sim.Players[i].Pos), Is.LessThan(0.01f));
                Assert.That(g.Players[i].RunPhase, Is.EqualTo(sim.Players[i].RunPhase));
                Assert.That(Vector3.Dot(g.Players[i].Dir, sim.Players[i].Dir), Is.GreaterThan(0.999f));
            }
        }

        [Test]
        public void Snapshot_RejectsJunk()
        {
            Assert.That(SnapshotFrame.FromBytes(new byte[] { 1, 2, 3 }, 0, 3), Is.Null);
            byte[] b = Played(5f).Capture(1, null).ToBytes();
            b[0] = 99;
            Assert.That(SnapshotFrame.FromBytes(b, 0, b.Length), Is.Null, "unknown version");
            byte[] cut = Played(5f).Capture(1, null).ToBytes();
            Assert.That(SnapshotFrame.FromBytes(cut, 0, cut.Length / 2), Is.Null, "half a frame");
        }

        [Test]
        public void ApplyFrame_MakesTheGuestMatchMatchTheHost()
        {
            var host = Played(25f);
            var guest = TwoHumans(77);
            byte[] b = host.Capture(1, null).ToBytes();
            SnapshotFrame f = SnapshotFrame.FromBytes(b, 0, b.Length);
            guest.ApplyFrame(f, f, 1f);
            Assert.That(guest.Phase, Is.EqualTo(host.Phase));
            Assert.That(guest.Owner, Is.EqualTo(host.Owner));
            Assert.That(guest.ControlledOf(1), Is.EqualTo(host.ControlledOf(1)));
            Assert.That(guest.Score, Is.EqualTo(host.Score));
            Assert.That(Vector3.Distance(guest.Players[5].Pos, host.Players[5].Pos), Is.LessThan(0.01f));
        }

        [Test]
        public void ApplyFrame_BlendsHalfway()
        {
            var a = Played(10f).Capture(1, null);
            var b = Played(10.1f).Capture(2, null);
            var guest = TwoHumans();
            guest.ApplyFrame(a, b, 0.5f);
            Vector3 mid = (a.Players[9].Pos + b.Players[9].Pos) * 0.5f;
            Assert.That(Vector3.Distance(guest.Players[9].Pos, mid), Is.LessThan(0.001f));
        }

        [Test]
        public void AwayHuman_ControlsTeamOne()
        {
            var sim = TwoHumans();
            for (int i = 0; i < 300; i++) sim.Step(default, default);
            Assert.That(sim.ControlledOf(1), Is.InRange(11, 21), "the away human controls an away player");
            Assert.That(sim.ControlledOf(0), Is.InRange(0, 10));
        }

        [Test]
        public void Input_PressesSurviveLostPackets()
        {
            var send = new InputSender();
            var recv = new InputReceiver();
            recv.Receive(send.Next(default));
            send.Next(new MatchInput { Pass = true }); // lost
            send.Next(new MatchInput { Pass = true }); // lost
            InputPacket p = send.Next(new MatchInput { Move = new Vector3(1, 0, 0) });
            byte[] b = p.ToBytes();
            Assert.That(InputPacket.TryRead(b, b.Length, out InputPacket q), Is.True);
            recv.Receive(q);
            recv.Receive(q); // repeated
            var steps = Enumerable.Range(0, 5).Select(_ => recv.Step()).ToList();
            Assert.That(steps.Count(s => s.Pass), Is.EqualTo(2), "both presses, once each");
            Assert.That(steps[0].Move.X, Is.EqualTo(1f).Within(0.01f));
        }

        [Test]
        public void Input_IgnoresOlderPackets()
        {
            var send = new InputSender();
            var recv = new InputReceiver();
            InputPacket early = send.Next(new MatchInput { Move = new Vector3(-1, 0, 0) });
            InputPacket late = send.Next(new MatchInput { Move = new Vector3(1, 0, 0) });
            recv.Receive(late);
            recv.Receive(early);
            Assert.That(recv.Step().Move.X, Is.GreaterThan(0.9f));
        }

        [Test]
        public void Events_ArriveOnceInOrder()
        {
            var log = new EventLog();
            var feed = new EventFeed();
            var got = new List<MatchEvent>();
            log.Add(new[] { new MatchEvent(MatchEventKind.Pass, 0, 1, Vector3.Zero), new MatchEvent(MatchEventKind.Pass, 0, 2, Vector3.Zero) });
            feed.Take(log.Recent, got);
            log.Add(new[] { new MatchEvent(MatchEventKind.Pass, 1, 3, Vector3.Zero) });
            feed.Take(log.Recent, got);
            feed.Take(log.Recent, got);
            Assert.That(got.Select(e => e.Player), Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void Hello_RoundTripsAndCleansTheClub()
        {
            var h = new HelloMessage { Name = "  Night Owls\n", Short = "nox", Kit = "zz", Trim = "#ffffff", Shorts = "000000", KeeperKit = "#00FF00", Rating = 1234 };
            byte[] b = h.ToBytes();
            HelloMessage r = HelloMessage.FromBytes(b, b.Length);
            Club c = r.ToClub("FRIEND", Clubs.Opponents[1], 0.8f);
            Assert.That(r.Version, Is.EqualTo(HelloMessage.Protocol));
            Assert.That(r.Rating, Is.EqualTo(1234));
            Assert.That(c.Name, Is.EqualTo("Night Owls"));
            Assert.That(c.Short, Is.EqualTo("NOX"));
            Assert.That(c.Kit, Is.EqualTo(Clubs.Opponents[1].Kit), "a bad colour falls back");
            Assert.That(c.Shorts, Is.EqualTo("#000000"));
            Assert.That(c.Rating, Is.EqualTo(0.8f));
            Assert.That(HelloMessage.FromBytes(b, 6), Is.Null, "cut short");
            byte[] silly = new HelloMessage { Rating = 999999 }.ToBytes();
            Assert.That(HelloMessage.FromBytes(silly, silly.Length).Rating, Is.EqualTo(SkillRating.Max), "a made-up rating is kept in range");
        }

        [Test]
        public void LossyLink_GuestStillPlaysAndSeesTheMatch()
        {
            var host = TwoHumans(11);
            var guest = TwoHumans(99);
            var send = new InputSender();
            var recv = new InputReceiver();
            var log = new EventLog();
            var feed = new EventFeed();
            var rng = new System.Random(5);
            var seen = new List<MatchEvent>();
            uint seq = 0;
            SnapshotFrame last = null;
            Vector3 start = Vector3.Zero;
            int ctl = -1;
            for (int step = 0; step < 60 * 20; step++)
            {
                // The guest holds the stick towards the home goal (-Z), and taps pass now and then.
                var mine = new MatchInput { Move = new Vector3(0, 0, -1), Pass = step % 200 == 100 };
                InputPacket p = send.Next(mine);
                if (rng.NextDouble() > 0.3) recv.Receive(p);
                host.Step(default, recv.Step());
                log.Add(host.Events);
                if (step % 3 == 0 && rng.NextDouble() > 0.3)
                {
                    byte[] b = host.Capture(++seq, log.Recent).ToBytes();
                    SnapshotFrame f = SnapshotFrame.FromBytes(b, 0, b.Length);
                    guest.ApplyFrame(last, f, 1f);
                    feed.Take(f.Events, seen);
                    last = f;
                }
                if (step == 60 * 5)
                {
                    ctl = host.ControlledOf(1);
                    start = host.Players[ctl].Pos;
                }
            }
            Assert.That(ctl, Is.InRange(11, 21));
            Assert.That(guest.Clock, Is.EqualTo(host.Clock).Within(0.2f), "the guest is at most a few packets behind");
            Assert.That(seen.Count, Is.GreaterThan(0), "events got through");
            Assert.That(seen.Select(e => e.Kind), Does.Contain(MatchEventKind.KickOff).Or.Contain(MatchEventKind.Pass));
            Assert.That(host.Players.Where(pl => pl.Team == 1).Min(pl => pl.Pos.Z), Is.LessThan(start.Z), "someone on the guest's side ran where they were told");
        }
    }
}
