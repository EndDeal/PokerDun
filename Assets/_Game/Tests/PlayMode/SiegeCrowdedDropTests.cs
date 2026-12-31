using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PokerDungeon.Application.Siege;
using PokerDungeon.Presentation.Siege;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PokerDungeon.Tests.PlayMode
{
    public sealed class SiegeCrowdedDropTests
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        private GameObject _host;
        private SiegeScreen _screen;
        private RectTransform _root;
        private PointerEventData _pointer;

        private T Read<T>(string name) => (T)typeof(SiegeScreen).GetField(name, Private).GetValue(_screen);
        private void Set(string name, object value) => typeof(SiegeScreen).GetField(name, Private).SetValue(_screen, value);
        private object Call(string name, params object[] args) => typeof(SiegeScreen).GetMethod(name, Private).Invoke(_screen, args);

        [UnitySetUp]
        public IEnumerator Start()
        {
            if (!UnityEngine.Application.isBatchMode) Assert.Ignore("Use isolated batch saves.");
            _host = new GameObject("Drop precision");
            if (!Object.FindAnyObjectByType<AudioListener>()) _host.AddComponent<AudioListener>();
            _screen = _host.AddComponent<SiegeScreen>();
            _screen.enabled = false;
            bool touch = UnityEngine.Application.isMobilePlatform ||
                System.Environment.GetCommandLineArgs().Contains("-siegeTouchQA");
            Set("_desktop", !touch);
            Set("_coach", false);
            Call("Fit");
            _root = Read<RectTransform>("_root");
            _pointer = new PointerEventData(EventSystem.current) { pointerId = touch ? 0 : -1 };
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Stop()
        {
            if (_host) Object.Destroy(_host);
            yield return null;
        }

        private SiegeRun Prepare(int target)
        {
            // Replay the original reported formation even after rebalancing Easy.
            var json = SiegeFormationBenchmark.Easy(Resources.Load<TextAsset>("SiegeBalance").text, 85);
            var r = SiegeRun.CreateForProfile(1427755939, json,
                null, null, difficulty: 0);
            r.Choose(r.Offer[0]);
            for (int wave = 1; wave <= target; wave++)
            {
                Assert.That(r.Wave, Is.EqualTo(wave));
                if (r.IsMarket)
                {
                    // The final shop now grants the sixth demon bonus and changes the last hand.
                    // Pass it to retain the original 13 front and 86 rear units, including IDs 6 and 44.
                    if (wave != 50)
                        foreach (var id in r.Offer)
                            if (r.BuyRelic(id)) break;
                    r.Choose(-1);
                }
                r.Reveal(-1);
                if (wave == target) break;
                var army = r.Units.Where(u => u.Ally).ToArray();
                if (army.Sum(u => u.MaxHp - u.Hp) > 40 && r.Mana >= r.HealCost) r.Heal();
                int clan = army.GroupBy(u => u.Clan).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
                if (r.Mana >= r.UpgradeCost(clan) + (wave % 5 == 4 ? 70 : 0)) r.Upgrade(clan);
                r.Fight();
                r.Tick(120);
                if (r.EliteReward) r.Choose(r.Offer[0]);
            }
            return r;
        }

        private void Show(SiegeRun r)
        {
            Set("_run", r);
            Call("Redraw");
            Canvas.ForceUpdateCanvases();
        }

        private Vector2 Point(float x, float y, float lift = 0)
        {
            var p = (Vector2)Call("PreparationPoint", x, y);
            return RectTransformUtility.WorldToScreenPoint(null,
                _root.TransformPoint(new Vector3(p.x - 800, 450 - p.y + lift)));
        }

        private void Drag(SiegeUnit actor, float x, float y)
        {
            _pointer.position = _pointer.pressPosition = Point(actor.X, actor.Y, 20);
            Call("StartPlacement", _pointer, actor.Id);
            Assert.That(Read<int>("_picked"), Is.EqualTo(actor.Id));
            _pointer.position = Point(x, y);
            Call("PreviewPlacement", _pointer);
            Assert.That(_root.Find("PlacementFloor/SwapHint"), Is.Null);
        }

        [UnityTest]
        public IEnumerator ProjectedOwnFootAndOccupiedNeighbourKeepNinetyNineAlliesStill()
        {
            var run = Prepare(50);
            Assert.That(run.Units.Count(u => u.Ally), Is.EqualTo(99));
            Show(run);
            yield return null;
            var a = run.Units.Single(u => u.Id == 6);
            var b = run.Units.Single(u => u.Id == 44);
            var here = (a.X, a.Y);
            var there = (b.X, b.Y);
            var positions = run.Units.Where(u => u.Ally).Select(u => (u.Id, u.X, u.Y)).ToArray();
            Drag(a, a.X, a.Y);
            Call("DropPlacement", _pointer);
            Assert.That(run.HasPlacements, Is.False);
            Assert.That(run.CanPlaceUnit(a.Id, b.X, b.Y), Is.False);
            Drag(a, b.X, b.Y);
            Assert.That((Color32)Read<Image>("_dropShadow").color, Is.EqualTo(new Color32(246,80,69,255)));
            Call("DropPlacement", _pointer);
            Assert.That((a.X, a.Y), Is.EqualTo(here));
            Assert.That((b.X, b.Y), Is.EqualTo(there));
            Assert.That(run.HasPlacements, Is.False);
            Assert.That(run.Units.Where(u => u.Ally).Select(u => (u.Id, u.X, u.Y)), Is.EqualTo(positions));
        }

        [UnityTest]
        public IEnumerator OccupiedDropKeepsEliteRiskEvenAcrossLaneEdge()
        {
            var run = Prepare(10);
            var army = run.Units.Where(u => u.Ally).ToArray();
            Assert.That(run.PlaceUnit(army[0].Id, 46, 58), Is.True);
            Assert.That(run.PlaceUnit(army[1].Id, 46, 46.5), Is.True);
            Show(run);
            yield return null;
            int risk = army.Count(u => run.InEliteStrike(u.X, u.Y));
            Drag(army[0], 46, 54);
            Assert.That((Color32)Read<Image>("_dropShadow").color, Is.EqualTo(new Color32(246,80,69,255)));
            Assert.That(Read<int>("_eliteCount"), Is.EqualTo(risk));
            Call("DropPlacement", _pointer);
            Assert.That(army[0].Y, Is.EqualTo(58));
            Assert.That(army[1].Y, Is.EqualTo(46.5f));
            Assert.That(Read<int>("_eliteCount"), Is.EqualTo(risk));
        }
    }
}
