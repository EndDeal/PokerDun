using System;
using System.Collections;
using System.Collections.Generic;
using PokerDungeon.Application.Combat;
using PokerDungeon.Application.Growth;
using PokerDungeon.Infrastructure.Data;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PokerDungeon.Presentation.Dungeon
{
    [RequireComponent(typeof(Canvas))]
    public sealed class DungeonCombatView : MonoBehaviour
    {
        [SerializeField] private BasicDungeonDataAsset _data;
        [SerializeField, Min(0.01f)] private float _travelSeconds = 0.55f;
        [SerializeField, Min(0f)] private float _resultSeconds = 0.45f;

        private readonly Dictionary<int, RectTransform> _tokens = new Dictionary<int, RectTransform>();
        private DungeonCombat _combat;
        private DungeonDefinition _definition;
        private DungeonRun _run;
        private DungeonHud _hud;
        private TMP_FontAsset _font;
        private GrowthHud _growthHud;
        private Button _manageButton;
        private TMP_Text _manageText;

        private void Start()
        {
            try
            {
                if (_data == null)
                {
                    throw new InvalidOperationException("던전 전투 데이터가 연결되지 않았습니다.");
                }
                _definition = _data.LoadDefinition();
                _run = _data.CreateRun(_definition);
                _font = LoadKoreanFont();
                _hud = new DungeonHud((RectTransform)transform, _font, _definition.Rooms.Count);
                if (!TryGetComponent<GraphicRaycaster>(out _))
                {
                    gameObject.AddComponent<GraphicRaycaster>();
                }
                if (EventSystem.current == null)
                {
                    new GameObject("Dungeon Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
                }
                var controls = DungeonHud.Rect((RectTransform)transform, "Dungeon Controls", 0, 0, 1640, 860);
                _manageButton = GrowthHud.CreateButton(controls, _font, "Management", "정비 · 상점", 685, 285, 230, 54,
                    OpenManagement, true, out _manageText);
                _growthHud = new GrowthHud((RectTransform)transform, _font, _run, _definition.Cards, BeginFight);
                BeginFight();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void OpenManagement()
        {
            if (_run.CoreHealth == 0)
            {
                SceneManager.LoadScene(gameObject.scene.buildIndex);
                return;
            }
            _growthHud.Open();
        }

        private void BeginFight()
        {
            if (!_run.TryStartCombat(out var definition))
            {
                return;
            }
            _definition = definition;
            _combat = _run.ActiveCombat;
            _growthHud.Close();
            _manageButton.gameObject.SetActive(false);
            foreach (var token in _tokens.Values)
            {
                token.gameObject.SetActive(false);
                Destroy(token.gameObject);
            }
            _tokens.Clear();
            StartCoroutine(Play());
        }

        private IEnumerator Play()
        {
            while (!_combat.IsFinished)
            {
                if (_combat.Step > 0)
                {
                    yield return new WaitForSecondsRealtime(_resultSeconds);
                    yield return MoveHeroes();
                }

                _combat.TryAdvance(_combat.Step);
                foreach (var hero in _combat.Heroes)
                {
                    if (!_tokens.TryGetValue(hero.Id, out var token))
                    {
                        token = _hud.AddHero(hero.Id);
                        _tokens.Add(hero.Id, token);
                    }
                    token.gameObject.SetActive(hero.Outcome == HeroOutcome.Active && !_combat.IsDefeated);
                }

                HeroEncounter focused = null;
                if (_combat.Events.Count > 0)
                {
                    focused = _combat.Heroes[_combat.Events[0].HeroId - 1];
                }
                _hud.Show(_combat, _definition, focused, _run.Gold, _run.MaxCoreHealth);
            }
            _run.TrySettleCombat();
            _manageText.text = _combat.IsDefeated ? "새 런" : "정비 · 상점";
            _manageButton.gameObject.SetActive(true);
        }

        private IEnumerator MoveHeroes()
        {
            var elapsed = 0f;
            while (elapsed < _travelSeconds)
            {
                elapsed += Time.unscaledDeltaTime;
                var progress = Mathf.SmoothStep(0f, 1f, elapsed / _travelSeconds);
                foreach (var hero in _combat.Heroes)
                {
                    if (hero.Outcome == HeroOutcome.Active)
                    {
                        var from = _hud.GetPosition(hero.RoomIndex);
                        var to = _hud.GetPosition(hero.RoomIndex + 1);
                        _tokens[hero.Id].anchoredPosition = new Vector2(
                            Mathf.Lerp(from, to, progress), DungeonHud.GetHeroLane(hero.Id));
                    }
                }
                yield return null;
            }
        }

        private static TMP_FontAsset LoadKoreanFont()
        {
            var font = TMP_FontAsset.CreateFontAsset("Malgun Gothic", "Regular")
                ?? TMP_FontAsset.CreateFontAsset("Apple SD Gothic Neo", "Regular")
                ?? TMP_FontAsset.CreateFontAsset("Noto Sans CJK KR", "Regular");
            if (font == null)
            {
                throw new InvalidOperationException("던전 UI에 사용할 한국어 시스템 글꼴을 찾을 수 없습니다.");
            }
            return font;
        }

        private void OnDestroy()
        {
            if (_font == null)
            {
                return;
            }
            foreach (var atlas in _font.atlasTextures)
            {
                if (atlas != null)
                {
                    Destroy(atlas);
                }
            }
            Destroy(_font.material);
            Destroy(_font);
        }
    }
}
