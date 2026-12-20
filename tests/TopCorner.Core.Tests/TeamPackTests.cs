using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using TopCorner.Core.Career;
using TopCorner.Core.Data;
using TopCorner.Core.Match;

namespace TopCorner.Core.Tests
{
    [NonParallelizable]
    public class TeamPackTests
    {
        [TearDown]
        public void PutTheBuiltInTeamsBack() => TeamPacks.Reset();

        static TeamPack OneClub(string id, string name, string code = null, string kit = null, float rating = 0f)
        {
            return new TeamPack { clubs = new List<ClubEntry> { new ClubEntry { id = id, name = name, code = code, kit = kit, rating = rating } } };
        }

        [Test]
        public void APackRenamesAClubButKeepsItsId()
        {
            Club red = Clubs.ById("RED");
            TeamPacks.Apply(OneClub("red", "River Town", "RVT", "00aa44", 0.9f));
            Assert.That(red.Name, Is.EqualTo("River Town"));
            Assert.That(red.Short, Is.EqualTo("RVT"));
            Assert.That(red.Kit, Is.EqualTo("#00AA44"));
            Assert.That(red.Rating, Is.EqualTo(0.9f));
            Assert.That(red.Id, Is.EqualTo("RED"));
            Assert.That(Clubs.ById("RED"), Is.SameAs(red));
            Assert.That(Clubs.ById("RVT"), Is.Null);
        }

        [Test]
        public void EmptyFieldsKeepTheBuiltInValues()
        {
            Club red = Clubs.ById("RED");
            string kit = red.Kit, code = red.Short;
            TeamPacks.Apply(OneClub("RED", "River Town"));
            Assert.That(red.Kit, Is.EqualTo(kit));
            Assert.That(red.Short, Is.EqualTo(code));
        }

        [Test]
        public void LaterLayersWinAndResetRestoresEverything()
        {
            Club red = Clubs.ById("RED");
            string original = red.Name;
            TeamPacks.Apply(OneClub("RED", "Downloaded Name", "DLN"), OneClub("RED", "My Own Name"));
            Assert.That(red.Name, Is.EqualTo("My Own Name"));
            Assert.That(red.Short, Is.EqualTo("DLN"), "the edit layer left the code alone");

            TeamPacks.Apply(OneClub("RED", "Only This"));
            Assert.That(red.Short, Is.Not.EqualTo("DLN"), "each Apply starts again from the built-in teams");

            TeamPacks.Reset();
            Assert.That(red.Name, Is.EqualTo(original));
        }

        [Test]
        public void BadEntriesAreDroppedNotTrusted()
        {
            var pack = new TeamPack
            {
                clubs = new List<ClubEntry>
                {
                    new ClubEntry { id = "NOPE", name = "Unknown" },
                    new ClubEntry { id = "RED", name = "   \n", code = "TOOLONG", kit = "blue", rating = 99f },
                    new ClubEntry { id = "RED", name = "Second time" },
                    null,
                },
                playerNames = new List<string> { "  A Player ", "A Player", "", null, new string('x', 60) },
                squad = new List<SquadEntry> { new SquadEntry { name = "Someone", position = "striker", overall = 400 }, new SquadEntry { name = "Nobody", position = "coach" } },
            };
            var problems = new List<string>();
            TeamPack clean = TeamPacks.Clean(pack, problems);

            Assert.That(clean.clubs.Count, Is.EqualTo(1));
            ClubEntry red = clean.clubs[0];
            Assert.That(red.name, Is.Null);
            Assert.That(red.code, Is.Null);
            Assert.That(red.kit, Is.Null);
            Assert.That(red.rating, Is.EqualTo(TeamPacks.MaxRating));
            Assert.That(clean.playerNames, Is.EqualTo(new[] { "A Player", new string('x', TeamPacks.MaxNameLength) }));
            Assert.That(clean.squad.Count, Is.EqualTo(1));
            Assert.That(clean.squad[0].position, Is.EqualTo("FWD"));
            Assert.That(clean.squad[0].overall, Is.EqualTo(95));
            Assert.That(problems.Count, Is.GreaterThanOrEqualTo(5));

            Assert.That(TeamPacks.Clean(null).IsEmpty, Is.True);
        }

        [Test]
        public void ExportThenApplyGivesTheSameTeams()
        {
            TeamPacks.Apply(OneClub("KGM", "Kings Park", "KPK", "#112233", 0.97f));
            TeamPack exported = TeamPacks.Export();
            Assert.That(exported.clubs.Count, Is.EqualTo(16));
            TeamPacks.Reset();
            TeamPacks.Apply(exported);
            Club k = Clubs.ById("KGM");
            Assert.That((k.Name, k.Short, k.Kit, k.Rating), Is.EqualTo(("Kings Park", "KPK", "#112233", 0.97f)));
        }

        [Test]
        public void TheMarketUsesTheNamePool()
        {
            var names = Enumerable.Range(1, 40).Select(i => "Pool Player " + i).ToList();
            TeamPacks.Apply(new TeamPack { playerNames = names });
            CareerData c = CareerRules.New(11);
            Assert.That(c.market.All(p => names.Contains(p.name)), Is.True);
            Assert.That(c.squad.All(p => names.Contains(p.name)), Is.True);
            Assert.That(c.market.Select(p => p.name).Distinct().Count(), Is.GreaterThan(Transfers.MarketSize - 3), "names mostly don't repeat");
        }

        [Test]
        public void ANewCareerUsesAUsableSquadFromTheFile()
        {
            string[] pos = { "GK", "GK", "DEF", "DEF", "DEF", "DEF", "DEF", "MID", "MID", "MID", "MID", "MID", "FWD", "FWD", "FWD" };
            var squad = pos.Select((p, i) => new SquadEntry { name = "Squad " + i, position = p, overall = 60 + i, age = 20 + i }).ToList();
            TeamPacks.Apply(new TeamPack { squad = squad });
            CareerData c = CareerRules.New(3);
            Assert.That(c.squad.Select(p => p.name), Is.EqualTo(squad.Select(s => s.name)));
            Assert.That(c.squad[14].overall, Is.EqualTo(74));
            Assert.That(Transfers.LineupValid(c), Is.True);
            Assert.That(c.squad.Select(p => p.id).Distinct().Count(), Is.EqualTo(15));
        }

        [Test]
        public void ASquadThatCannotFillTheTeamIsIgnored()
        {
            var squad = Enumerable.Range(0, 15).Select(i => new SquadEntry { name = "Forward " + i, position = "FWD" }).ToList();
            TeamPacks.Apply(new TeamPack { squad = squad });
            Assert.That(TeamPacks.UsableSquad(), Is.Null);
            CareerData c = CareerRules.New(3);
            Assert.That(c.squad.Count, Is.EqualTo(16), "falls back to the made-up squad");
        }

        [Test]
        public void SavesKeepWorkingAfterAClubIsRenamed()
        {
            CareerData c = CareerRules.New(8);
            TeamPacks.Apply(OneClub("HBC", "My Club", "MYC"));
            Assert.That(CareerRules.UserId, Is.EqualTo("HBC"));
            Assert.That(CareerRules.UserFixture(c), Is.Not.Null);
            Assert.That(CareerRules.Repair(c), Is.Not.Null);
        }

        [Test]
        public void CodesAndColoursAreChecked()
        {
            Assert.That(TeamPacks.Code(" ab1 "), Is.EqualTo("AB1"));
            Assert.That(TeamPacks.Code("A"), Is.Null);
            Assert.That(TeamPacks.Code("A-B"), Is.Null);
            Assert.That(TeamPacks.Colour("#ff00Aa"), Is.EqualTo("#FF00AA"));
            Assert.That(TeamPacks.Colour("#ff00a"), Is.Null);
            Assert.That(TeamPacks.Colour("#gg0000"), Is.Null);
        }
    }
}
