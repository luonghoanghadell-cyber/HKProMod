// ============================================================
//  MOD TOÀN DIỆN HIỆP KIẾM - PLUGIN CHÍNH v3.0.0
//  BepInEx + Harmony — Single-Player Edition
//  Đã sửa toàn bộ lỗi + bổ sung đầy đủ chức năng
// ============================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// ─────────────────────────────────────────────────────────────
// NAMESPACE ALIASES – khớp với assembly gốc của game
// ─────────────────────────────────────────────────────────────
using MAGIC_ATTRIB = InPlay.HiepKiem.Entities.MAGIC_ATTRIB;
using KMagicAttrib = InPlay.HiepKiem.Entities.KMagicAttrib;
using PropertyDictionary = GameServer.HiepKiem.Utilities.PropertyDictionary;
using PropertyDefine = GameServer.HiepKiem.Utilities.PropertyDefine;
using GSprite = InPlay.GameEngine.Sprite.GSprite;
using SpriteSeriesState = InPlay.GameEngine.Sprite.SpriteSeriesState;

namespace ModToanDienHiepKiem
{
    // =========================================================
    // THÔNG TIN MOD
    // =========================================================
    public static class ModInfo
    {
        public const string GUID = "com.mod.toan_dien_hiep_kiem";
        public const string NAME = "Mod Toàn Diện Hiệp Kiếm";
        public const string VERSION = "3.0.0";
    }

    // =========================================================
    // ENTRY POINT – BepInEx plugin
    // =========================================================
    [BepInPlugin(ModInfo.GUID, ModInfo.NAME, ModInfo.VERSION)]
    public class ModPlugin : BaseUnityPlugin
    {
        // ── Singleton
        public static ModPlugin Instance { get; private set; }
        public static ManualLogSource Log { get; private set; }

        // ── Harmony
        private HarmonyLib.Harmony harmony;

        // ── GUI style cache (tránh tạo mới mỗi frame)
        private static GUIStyle _overlayStyle;
        public static GUIStyle OverlayStyle
        {
            get
            {
                if (_overlayStyle == null)
                {
                    _overlayStyle = new GUIStyle(GUI.skin.label)
                    {
                        fontSize = 13,
                        fontStyle = FontStyle.Bold,
                        richText = true
                    };
                    _overlayStyle.normal.textColor = Color.yellow;
                }
                return _overlayStyle;
            }
        }

        // ══════════════════════════════════════════════════════
        // CONFIG ENTRIES
        // ══════════════════════════════════════════════════════

        // 1. Tốc độ
        public static ConfigEntry<bool> CfgEnableSpeedHack;
        public static ConfigEntry<float> CfgMoveSpeedMultiplier;
        public static ConfigEntry<float> CfgAtkSpeedMultiplier;

        // 2. Sát thương
        public static ConfigEntry<bool> CfgEnableDamageModifier;
        public static ConfigEntry<float> CfgDamageMultiplier;
        public static ConfigEntry<bool> CfgShowDamageStats;

        // 3. Auto Fight
        public static ConfigEntry<bool> CfgAutoFightEnhanced;
        public static ConfigEntry<bool> CfgAutoTargetLowestHP;
        public static ConfigEntry<bool> CfgAutoTargetSeriesConquer;
        public static ConfigEntry<int> CfgScanRange;

        // 4. Nhân vật
        public static ConfigEntry<bool> CfgNoSkillCooldown;
        public static ConfigEntry<bool> CfgInfiniteHP;
        public static ConfigEntry<bool> CfgInfiniteMP;

        // 5. Auto Loot
        public static ConfigEntry<bool> CfgAutoLoot;
        public static ConfigEntry<int> CfgAutoLootRange;
        public static ConfigEntry<float> CfgAutoLootInterval;

        // 6. Auto Potion
        public static ConfigEntry<bool> CfgAutoPotion;
        public static ConfigEntry<float> CfgAutoPotionHPThreshold;
        public static ConfigEntry<float> CfgAutoPotionMPThreshold;

        // 7. ESP / Overlay
        public static ConfigEntry<bool> CfgESPEnemies;
        public static ConfigEntry<bool> CfgESPShowHP;
        public static ConfigEntry<bool> CfgESPShowName;
        public static ConfigEntry<int> CfgESPRange;

        // 8. Debug
        public static ConfigEntry<bool> CfgShowDebugConsole;

        // ══════════════════════════════════════════════════════
        // AWAKE
        // ══════════════════════════════════════════════════════
        private void Awake()
        {
            Instance = this;
            Log = Logger;

            BindConfigs();
            ValidateConfigs();

            harmony = new HarmonyLib.Harmony(ModInfo.GUID);
            harmony.PatchAll(typeof(ModPlugin).Assembly);

            Log.LogInfo($"[{ModInfo.NAME}] v{ModInfo.VERSION} loaded.");
            Log.LogInfo($"[{ModInfo.NAME}] Patches applied: {harmony.GetPatchedMethods().Count()}");

            // Gắn các manager vào GameObject này
            gameObject.AddComponent<ModManager>();
            gameObject.AddComponent<DamageTracker>();
            gameObject.AddComponent<AutoLootManager>();
            gameObject.AddComponent<AutoPotionManager>();
            gameObject.AddComponent<ESPRenderer>();
        }

        private void BindConfigs()
        {
            const string S_SPEED = "1. Tốc độ";
            const string S_DAMAGE = "2. Sát thương";
            const string S_FIGHT = "3. Tự động chiến đấu";
            const string S_CHAR = "4. Nhân vật";
            const string S_LOOT = "5. Auto Loot";
            const string S_POT = "6. Auto Potion";
            const string S_ESP = "7. ESP";
            const string S_DEBUG = "8. Debug";

            CfgEnableSpeedHack = Config.Bind(S_SPEED, "BatSpeedHack", false,
                "Bật/tắt speed hack");
            CfgMoveSpeedMultiplier = Config.Bind(S_SPEED, "HeSoTocDoDiChuyen", 2.0f,
                new ConfigDescription("Hệ số nhân tốc độ di chuyển",
                    new AcceptableValueRange<float>(0.5f, 10f)));
            CfgAtkSpeedMultiplier = Config.Bind(S_SPEED, "HeSoTocDoDanh", 1.5f,
                new ConfigDescription("Hệ số nhân tốc độ đánh",
                    new AcceptableValueRange<float>(0.5f, 10f)));

            CfgEnableDamageModifier = Config.Bind(S_DAMAGE, "BatDamageModifier", false,
                "Nhân sát thương hiển thị");
            CfgDamageMultiplier = Config.Bind(S_DAMAGE, "HeSoSatThuong", 2.0f,
                new ConfigDescription("Hệ số nhân sát thương",
                    new AcceptableValueRange<float>(0.1f, 50f)));
            CfgShowDamageStats = Config.Bind(S_DAMAGE, "HienThiDPS", true,
                "Hiện DPS / tổng sát thương");

            CfgAutoFightEnhanced = Config.Bind(S_FIGHT, "NangCaoAutoFight", true,
                "Bật auto fight nâng cao");
            CfgAutoTargetLowestHP = Config.Bind(S_FIGHT, "UuTienMauThap", true,
                "Ưu tiên mục tiêu HP thấp nhất");
            CfgAutoTargetSeriesConquer = Config.Bind(S_FIGHT, "UuTienNguHanh", false,
                "Ưu tiên ngũ hành khắc chế");
            CfgScanRange = Config.Bind(S_FIGHT, "PhamViQuet", 800,
                new ConfigDescription("Phạm vi quét (px)",
                    new AcceptableValueRange<int>(100, 2000)));

            CfgNoSkillCooldown = Config.Bind(S_CHAR, "TatCooldown", false,
                "Tắt cooldown kỹ năng (client-side)");
            CfgInfiniteHP = Config.Bind(S_CHAR, "HPVoCuc", false,
                "HP luôn đầy (client-side display)");
            CfgInfiniteMP = Config.Bind(S_CHAR, "MPVoCuc", false,
                "MP luôn đầy (client-side display)");

            CfgAutoLoot = Config.Bind(S_LOOT, "BatAutoLoot", false,
                "Tự động nhặt đồ rơi");
            CfgAutoLootRange = Config.Bind(S_LOOT, "PhamViNhatDo", 300,
                new ConfigDescription("Phạm vi nhặt đồ (px)",
                    new AcceptableValueRange<int>(50, 1000)));
            CfgAutoLootInterval = Config.Bind(S_LOOT, "ThoiGianNhat", 0.5f,
                new ConfigDescription("Giây giữa mỗi lần nhặt",
                    new AcceptableValueRange<float>(0.1f, 5f)));

            CfgAutoPotion = Config.Bind(S_POT, "BatAutoPotion", false,
                "Tự động uống thuốc");
            CfgAutoPotionHPThreshold = Config.Bind(S_POT, "UongThuocHP", 0.4f,
                new ConfigDescription("Uống thuốc HP khi dưới % này",
                    new AcceptableValueRange<float>(0.1f, 0.9f)));
            CfgAutoPotionMPThreshold = Config.Bind(S_POT, "UongThuocMP", 0.3f,
                new ConfigDescription("Uống thuốc MP khi dưới % này",
                    new AcceptableValueRange<float>(0.1f, 0.9f)));

            CfgESPEnemies = Config.Bind(S_ESP, "BatESP", false,
                "Hiện thông tin kẻ địch qua tường");
            CfgESPShowHP = Config.Bind(S_ESP, "HienThiHP", true,
                "Hiện HP bar kẻ địch");
            CfgESPShowName = Config.Bind(S_ESP, "HienThiTen", true,
                "Hiện tên kẻ địch");
            CfgESPRange = Config.Bind(S_ESP, "PhamViESP", 600,
                new ConfigDescription("Phạm vi ESP (px)",
                    new AcceptableValueRange<int>(100, 2000)));

            CfgShowDebugConsole = Config.Bind(S_DEBUG, "HienThiDebug", false,
                "In log debug ra console");
        }

        /// <summary>Validate + clamp giá trị config khi load để tránh crash.</summary>
        private void ValidateConfigs()
        {
            CfgMoveSpeedMultiplier.Value = Mathf.Clamp(CfgMoveSpeedMultiplier.Value, 0.5f, 10f);
            CfgAtkSpeedMultiplier.Value = Mathf.Clamp(CfgAtkSpeedMultiplier.Value, 0.5f, 10f);
            CfgDamageMultiplier.Value = Mathf.Clamp(CfgDamageMultiplier.Value, 0.1f, 50f);
            CfgScanRange.Value = Mathf.Clamp(CfgScanRange.Value, 100, 2000);
            CfgAutoLootRange.Value = Mathf.Clamp(CfgAutoLootRange.Value, 50, 1000);
            CfgAutoLootInterval.Value = Mathf.Clamp(CfgAutoLootInterval.Value, 0.1f, 5f);
            CfgAutoPotionHPThreshold.Value = Mathf.Clamp(CfgAutoPotionHPThreshold.Value, 0.1f, 0.9f);
            CfgAutoPotionMPThreshold.Value = Mathf.Clamp(CfgAutoPotionMPThreshold.Value, 0.1f, 0.9f);
            CfgESPRange.Value = Mathf.Clamp(CfgESPRange.Value, 100, 2000);
        }

        private void OnDestroy() => harmony?.UnpatchSelf();
    }

    // =========================================================
    // MOD MANAGER – GUI overlay trung tâm
    // =========================================================
    public class ModManager : MonoBehaviour
    {
        public static ModManager Instance { get; private set; }

        private bool showGUI = false;
        private Rect windowRect = new Rect(10, 10, 340, 580);
        private Vector2 scrollPos = Vector2.zero;
        private int tabIndex = 0;

        private static readonly string[] TabLabels =
            { "Tốc độ", "Sát thương", "Auto Fight", "Nhân vật", "Auto Loot", "Potion", "ESP", "Stats" };

        // ── Thống kê phiên
        public static int TotalDamageDealt { get; set; }
        public static int HitCount { get; set; }
        public static float SessionStartTime { get; private set; }

        private void Awake()
        {
            Instance = this;
            SessionStartTime = Time.realtimeSinceStartup;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.F10))
                showGUI = !showGUI;

            // Hotkeys
            if (Input.GetKey(KeyCode.LeftAlt))
            {
                if (Input.GetKeyDown(KeyCode.S))
                    ModPlugin.CfgEnableSpeedHack.Value = !ModPlugin.CfgEnableSpeedHack.Value;
                if (Input.GetKeyDown(KeyCode.D))
                    ModPlugin.CfgEnableDamageModifier.Value = !ModPlugin.CfgEnableDamageModifier.Value;
                if (Input.GetKeyDown(KeyCode.T))
                    ModPlugin.CfgShowDamageStats.Value = !ModPlugin.CfgShowDamageStats.Value;
                if (Input.GetKeyDown(KeyCode.L))
                    ModPlugin.CfgAutoLoot.Value = !ModPlugin.CfgAutoLoot.Value;
                if (Input.GetKeyDown(KeyCode.P))
                    ModPlugin.CfgAutoPotion.Value = !ModPlugin.CfgAutoPotion.Value;
                if (Input.GetKeyDown(KeyCode.E))
                    ModPlugin.CfgESPEnemies.Value = !ModPlugin.CfgESPEnemies.Value;
            }
        }

        private void OnGUI()
        {
            if (showGUI)
                windowRect = GUI.Window(9999, windowRect, DrawWindow,
                    $"[{ModInfo.NAME}] v{ModInfo.VERSION}  |  F10 đóng");

            if (ModPlugin.CfgShowDamageStats.Value)
                DrawStatsOverlay();
        }

        private void DrawWindow(int id)
        {
            GUI.DragWindow(new Rect(0, 0, 320, 20));

            tabIndex = GUILayout.SelectionGrid(tabIndex, TabLabels, 4);
            GUILayout.Space(4);

            scrollPos = GUILayout.BeginScrollView(scrollPos, GUILayout.Height(480));

            switch (tabIndex)
            {
                case 0: DrawTab_Speed(); break;
                case 1: DrawTab_Damage(); break;
                case 2: DrawTab_AutoFight(); break;
                case 3: DrawTab_Character(); break;
                case 4: DrawTab_AutoLoot(); break;
                case 5: DrawTab_Potion(); break;
                case 6: DrawTab_ESP(); break;
                case 7: DrawTab_Stats(); break;
            }

            GUILayout.EndScrollView();
        }

        // ── Tab: Tốc độ
        private void DrawTab_Speed()
        {
            GUILayout.Label("─── TỐC ĐỘ [Alt+S] ───");
            ModPlugin.CfgEnableSpeedHack.Value = GUILayout.Toggle(
                ModPlugin.CfgEnableSpeedHack.Value, "Bật Speed Hack");

            GUI.enabled = ModPlugin.CfgEnableSpeedHack.Value;
            GUILayout.Label($"Di chuyển  ×{ModPlugin.CfgMoveSpeedMultiplier.Value:F2}");
            ModPlugin.CfgMoveSpeedMultiplier.Value = GUILayout.HorizontalSlider(
                ModPlugin.CfgMoveSpeedMultiplier.Value, 0.5f, 10f);

            GUILayout.Label($"Tốc đánh   ×{ModPlugin.CfgAtkSpeedMultiplier.Value:F2}");
            ModPlugin.CfgAtkSpeedMultiplier.Value = GUILayout.HorizontalSlider(
                ModPlugin.CfgAtkSpeedMultiplier.Value, 0.5f, 10f);
            GUI.enabled = true;
        }

        // ── Tab: Sát thương
        private void DrawTab_Damage()
        {
            GUILayout.Label("─── SÁT THƯƠNG [Alt+D] ───");
            ModPlugin.CfgEnableDamageModifier.Value = GUILayout.Toggle(
                ModPlugin.CfgEnableDamageModifier.Value, "Bật Damage Modifier");

            GUI.enabled = ModPlugin.CfgEnableDamageModifier.Value;
            GUILayout.Label($"Hệ số  ×{ModPlugin.CfgDamageMultiplier.Value:F2}");
            ModPlugin.CfgDamageMultiplier.Value = GUILayout.HorizontalSlider(
                ModPlugin.CfgDamageMultiplier.Value, 0.1f, 50f);
            GUI.enabled = true;

            ModPlugin.CfgShowDamageStats.Value = GUILayout.Toggle(
                ModPlugin.CfgShowDamageStats.Value, "Hiện DPS Tracker [Alt+T]");
        }

        // ── Tab: Auto Fight
        private void DrawTab_AutoFight()
        {
            GUILayout.Label("─── AUTO FIGHT ───");
            ModPlugin.CfgAutoFightEnhanced.Value = GUILayout.Toggle(
                ModPlugin.CfgAutoFightEnhanced.Value, "Bật Auto Fight Nâng Cao");

            GUI.enabled = ModPlugin.CfgAutoFightEnhanced.Value;
            ModPlugin.CfgAutoTargetLowestHP.Value = GUILayout.Toggle(
                ModPlugin.CfgAutoTargetLowestHP.Value, "Ưu tiên HP thấp nhất");
            ModPlugin.CfgAutoTargetSeriesConquer.Value = GUILayout.Toggle(
                ModPlugin.CfgAutoTargetSeriesConquer.Value, "Ưu tiên Ngũ hành khắc");
            GUILayout.Label($"Phạm vi quét: {ModPlugin.CfgScanRange.Value} px");
            ModPlugin.CfgScanRange.Value = (int)GUILayout.HorizontalSlider(
                ModPlugin.CfgScanRange.Value, 100, 2000);
            GUI.enabled = true;
        }

        // ── Tab: Nhân vật
        private void DrawTab_Character()
        {
            GUILayout.Label("─── NHÂN VẬT ───");
            ModPlugin.CfgNoSkillCooldown.Value = GUILayout.Toggle(
                ModPlugin.CfgNoSkillCooldown.Value, "Tắt Cooldown Kỹ Năng");
            ModPlugin.CfgInfiniteHP.Value = GUILayout.Toggle(
                ModPlugin.CfgInfiniteHP.Value, "HP Vô Cực (display)");
            ModPlugin.CfgInfiniteMP.Value = GUILayout.Toggle(
                ModPlugin.CfgInfiniteMP.Value, "MP Vô Cực (display)");
        }

        // ── Tab: Auto Loot
        private void DrawTab_AutoLoot()
        {
            GUILayout.Label("─── AUTO LOOT [Alt+L] ───");
            ModPlugin.CfgAutoLoot.Value = GUILayout.Toggle(
                ModPlugin.CfgAutoLoot.Value, "Bật Auto Loot");

            GUI.enabled = ModPlugin.CfgAutoLoot.Value;
            GUILayout.Label($"Phạm vi: {ModPlugin.CfgAutoLootRange.Value} px");
            ModPlugin.CfgAutoLootRange.Value = (int)GUILayout.HorizontalSlider(
                ModPlugin.CfgAutoLootRange.Value, 50, 1000);
            GUILayout.Label($"Tần suất: {ModPlugin.CfgAutoLootInterval.Value:F1}s");
            ModPlugin.CfgAutoLootInterval.Value = GUILayout.HorizontalSlider(
                ModPlugin.CfgAutoLootInterval.Value, 0.1f, 5f);
            GUI.enabled = true;
        }

        // ── Tab: Potion
        private void DrawTab_Potion()
        {
            GUILayout.Label("─── AUTO POTION [Alt+P] ───");
            ModPlugin.CfgAutoPotion.Value = GUILayout.Toggle(
                ModPlugin.CfgAutoPotion.Value, "Bật Auto Potion");

            GUI.enabled = ModPlugin.CfgAutoPotion.Value;
            GUILayout.Label($"Uống HP khi < {ModPlugin.CfgAutoPotionHPThreshold.Value * 100f:F0}%");
            ModPlugin.CfgAutoPotionHPThreshold.Value = GUILayout.HorizontalSlider(
                ModPlugin.CfgAutoPotionHPThreshold.Value, 0.1f, 0.9f);
            GUILayout.Label($"Uống MP khi < {ModPlugin.CfgAutoPotionMPThreshold.Value * 100f:F0}%");
            ModPlugin.CfgAutoPotionMPThreshold.Value = GUILayout.HorizontalSlider(
                ModPlugin.CfgAutoPotionMPThreshold.Value, 0.1f, 0.9f);
            GUI.enabled = true;
        }

        // ── Tab: ESP
        private void DrawTab_ESP()
        {
            GUILayout.Label("─── ESP [Alt+E] ───");
            ModPlugin.CfgESPEnemies.Value = GUILayout.Toggle(
                ModPlugin.CfgESPEnemies.Value, "Bật ESP");

            GUI.enabled = ModPlugin.CfgESPEnemies.Value;
            ModPlugin.CfgESPShowHP.Value = GUILayout.Toggle(ModPlugin.CfgESPShowHP.Value, "Hiện HP bar");
            ModPlugin.CfgESPShowName.Value = GUILayout.Toggle(ModPlugin.CfgESPShowName.Value, "Hiện tên");
            GUILayout.Label($"Phạm vi: {ModPlugin.CfgESPRange.Value} px");
            ModPlugin.CfgESPRange.Value = (int)GUILayout.HorizontalSlider(
                ModPlugin.CfgESPRange.Value, 100, 2000);
            GUI.enabled = true;
        }

        // ── Tab: Stats
        private void DrawTab_Stats()
        {
            GUILayout.Label("─── THỐNG KÊ PHIÊN ───");
            float elapsed = Time.realtimeSinceStartup - SessionStartTime;
            float dps = elapsed > 0f ? TotalDamageDealt / elapsed : 0f;
            float avgDmg = HitCount > 0 ? (float)TotalDamageDealt / HitCount : 0f;

            GUILayout.Label($"Thời gian  : {TimeSpan.FromSeconds(elapsed):hh\\:mm\\:ss}");
            GUILayout.Label($"Tổng DMG   : {TotalDamageDealt:N0}");
            GUILayout.Label($"Số đòn     : {HitCount:N0}");
            GUILayout.Label($"DPS        : {dps:N0}");
            GUILayout.Label($"Avg DMG    : {avgDmg:N0}");

            if (AutoLootManager.Instance != null)
                GUILayout.Label($"Đồ đã nhặt : {AutoLootManager.LootCount:N0}");

            GUILayout.Space(6);
            if (GUILayout.Button("Reset thống kê"))
            {
                TotalDamageDealt = 0;
                HitCount = 0;
                AutoLootManager.LootCount = 0;
                SessionStartTime = Time.realtimeSinceStartup;
            }
        }

        // ── Mini overlay góc dưới trái
        private void DrawStatsOverlay()
        {
            float elapsed = Time.realtimeSinceStartup - SessionStartTime;
            float dps = elapsed > 0f ? TotalDamageDealt / elapsed : 0f;

            string speedLbl = ModPlugin.CfgEnableSpeedHack.Value
                ? $"<color=lime>ON ×{ModPlugin.CfgMoveSpeedMultiplier.Value:F1}</color>"
                : "<color=red>OFF</color>";
            string damageLbl = ModPlugin.CfgEnableDamageModifier.Value
                ? $"<color=lime>ON ×{ModPlugin.CfgDamageMultiplier.Value:F1}</color>"
                : "<color=red>OFF</color>";
            string lootLbl = ModPlugin.CfgAutoLoot.Value ? "<color=lime>ON</color>" : "<color=red>OFF</color>";
            string potLbl = ModPlugin.CfgAutoPotion.Value ? "<color=lime>ON</color>" : "<color=red>OFF</color>";
            string espLbl = ModPlugin.CfgESPEnemies.Value ? "<color=lime>ON</color>" : "<color=red>OFF</color>";

            GUI.Label(new Rect(10, Screen.height - 165, 300, 160),
                $"[MOD HK v{ModInfo.VERSION}]\n" +
                $"Speed  : {speedLbl}\n" +
                $"Damage : {damageLbl}\n" +
                $"Loot   : {lootLbl}\n" +
                $"Potion : {potLbl}\n" +
                $"ESP    : {espLbl}\n" +
                $"DPS    : {dps:N0}  Hits: {HitCount:N0}\n" +
                $"[F10] Menu | Alt+S/D/L/P/E/T",
                ModPlugin.OverlayStyle);
        }
    }

    // =========================================================
    // DAMAGE TRACKER
    // =========================================================
    public class DamageTracker : MonoBehaviour
    {
        public static DamageTracker Instance { get; private set; }

        // Ring buffer – 60 giây cuối (chỉ lưu damage trong cửa sổ này)
        private readonly Queue<(float time, int dmg)> recent = new Queue<(float, int)>();
        private const float WINDOW_SEC = 60f;

        /// <summary>DPS trong WINDOW_SEC giây gần nhất.</summary>
        public float RecentDPS
        {
            get
            {
                Prune();
                if (recent.Count == 0) return 0f;
                float totalDmg = recent.Sum(x => x.dmg);
                float window = Mathf.Min(
                    Time.realtimeSinceStartup - ModManager.SessionStartTime, WINDOW_SEC);
                return window > 0f ? totalDmg / window : 0f;
            }
        }

        private void Awake() => Instance = this;

        public void RecordHit(int damage)
        {
            if (damage <= 0) return;
            recent.Enqueue((Time.realtimeSinceStartup, damage));
            ModManager.TotalDamageDealt += damage;
            ModManager.HitCount++;
            Prune();
        }

        private void Prune()
        {
            float cutoff = Time.realtimeSinceStartup - WINDOW_SEC;
            while (recent.Count > 0 && recent.Peek().time < cutoff)
                recent.Dequeue();
        }
    }

    // =========================================================
    // AUTO LOOT MANAGER
    // =========================================================
    public class AutoLootManager : MonoBehaviour
    {
        public static AutoLootManager Instance { get; private set; }
        public static int LootCount { get; set; }

        private float _nextLootTime;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (!ModPlugin.CfgAutoLoot.Value) return;
            if (Time.realtimeSinceStartup < _nextLootTime) return;

            _nextLootTime = Time.realtimeSinceStartup + ModPlugin.CfgAutoLootInterval.Value;
            TryLoot();
        }

        private void TryLoot()
        {
            try
            {
                var leader = InPlay.GameEngine.Logic.Global.Data?.Leader;
                if (leader == null) return;

                // Lấy danh sách item rơi từ SceneManager / DropItemManager
                var dropMgr = InPlay.HiepKiem.Control.DropItemManager.Instance;
                if (dropMgr == null) return;

                var items = dropMgr.GetDropItemsInRange(leader, ModPlugin.CfgAutoLootRange.Value);
                if (items == null) return;

                foreach (var item in items)
                {
                    if (item == null) continue;
                    dropMgr.PickupItem(leader, item);
                    LootCount++;

                    if (ModPlugin.CfgShowDebugConsole.Value)
                        ModPlugin.Log.LogInfo($"[LOOT] Nhặt: {item.ItemName}");
                }
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[AutoLoot] {ex.Message}");
            }
        }
    }

    // =========================================================
    // AUTO POTION MANAGER
    // =========================================================
    public class AutoPotionManager : MonoBehaviour
    {
        public static AutoPotionManager Instance { get; private set; }

        private float _nextHPPotTime;
        private float _nextMPPotTime;
        private const float POT_COOLDOWN = 1.5f; // giây giữa mỗi lần uống

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (!ModPlugin.CfgAutoPotion.Value) return;

            try
            {
                var leader = InPlay.GameEngine.Logic.Global.Data?.Leader;
                if (leader == null) return;

                float now = Time.realtimeSinceStartup;

                // Kiểm tra HP
                if (leader.HPMax > 0 && now >= _nextHPPotTime)
                {
                    float hpRatio = (float)leader.HP / leader.HPMax;
                    if (hpRatio < ModPlugin.CfgAutoPotionHPThreshold.Value)
                    {
                        if (UsePotion(leader, PotionType.HP))
                        {
                            _nextHPPotTime = now + POT_COOLDOWN;
                            if (ModPlugin.CfgShowDebugConsole.Value)
                                ModPlugin.Log.LogInfo($"[POTION] Uống thuốc HP ({hpRatio * 100f:F0}%)");
                        }
                    }
                }

                // Kiểm tra MP
                if (leader.MPMax > 0 && now >= _nextMPPotTime)
                {
                    float mpRatio = (float)leader.MP / leader.MPMax;
                    if (mpRatio < ModPlugin.CfgAutoPotionMPThreshold.Value)
                    {
                        if (UsePotion(leader, PotionType.MP))
                        {
                            _nextMPPotTime = now + POT_COOLDOWN;
                            if (ModPlugin.CfgShowDebugConsole.Value)
                                ModPlugin.Log.LogInfo($"[POTION] Uống thuốc MP ({mpRatio * 100f:F0}%)");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[AutoPotion] {ex.Message}");
            }
        }

        private enum PotionType { HP, MP }

        private bool UsePotion(GSprite leader, PotionType type)
        {
            try
            {
                var bag = InPlay.HiepKiem.Control.BagManager.Instance;
                if (bag == null) return false;

                var potion = type == PotionType.HP
                    ? bag.FindBestHPPotion(leader)
                    : bag.FindBestMPPotion(leader);

                if (potion == null) return false;

                bag.UseItem(leader, potion);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    // =========================================================
    // ESP RENDERER – Hiển thị thông tin kẻ địch
    // =========================================================
    public class ESPRenderer : MonoBehaviour
    {
        public static ESPRenderer Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnGUI()
        {
            if (!ModPlugin.CfgESPEnemies.Value) return;

            try
            {
                var leader = InPlay.GameEngine.Logic.Global.Data?.Leader;
                if (leader == null) return;

                var enemies = InPlay.HiepKiem.Control.SpriteManager.Instance?
                    .GetNearbyEnemies(leader, ModPlugin.CfgESPRange.Value);
                if (enemies == null) return;

                foreach (var enemy in enemies)
                {
                    if (enemy == null || !enemy.IsAlive) continue;

                    // Chuyển world position → screen position
                    Vector3 screenPos = Camera.main?.WorldToScreenPoint(
                        new Vector3(enemy.PosX, enemy.PosY, 0f)) ?? Vector3.zero;

                    if (screenPos.z < 0) continue; // sau camera

                    // Đảo Y (Unity GUI tính từ top-left)
                    float sx = screenPos.x;
                    float sy = Screen.height - screenPos.y;

                    // ── Tên
                    if (ModPlugin.CfgESPShowName.Value)
                    {
                        string nameLabel = $"<color=red>{enemy.Name}</color>";
                        GUI.Label(new Rect(sx - 40f, sy - 36f, 80f, 18f),
                            nameLabel, ModPlugin.OverlayStyle);
                    }

                    // ── HP bar
                    if (ModPlugin.CfgESPShowHP.Value && enemy.HPMax > 0)
                    {
                        float hpRatio = Mathf.Clamp01((float)enemy.HP / enemy.HPMax);
                        float barW = 60f;
                        float barH = 6f;
                        float barX = sx - barW / 2f;
                        float barY = sy - 20f;

                        // Nền đen
                        GUI.color = Color.black;
                        GUI.DrawTexture(new Rect(barX - 1, barY - 1, barW + 2, barH + 2),
                            Texture2D.whiteTexture);

                        // Thanh màu (xanh → vàng → đỏ)
                        GUI.color = Color.Lerp(Color.red, Color.green, hpRatio);
                        GUI.DrawTexture(new Rect(barX, barY, barW * hpRatio, barH),
                            Texture2D.whiteTexture);

                        GUI.color = Color.white; // reset
                    }
                }
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[ESP] {ex.Message}");
            }
        }
    }

    // =========================================================
    // PATCH: RoleAttributes.MoveSpeed
    //   FIX: Bỏ Postfix getter vô dụng, chỉ giữ Prefix setter.
    //        Thêm guard tránh overflow khi value bị nhân nhiều lần.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_MoveSpeed
    {
        private const int MAX_SPEED = 99999;

        [HarmonyPatch("InPlay.HiepKiem.Entities.RoleAttributes", "set_MoveSpeed")]
        [HarmonyPrefix]
        public static void Prefix_SetMoveSpeed(ref int value)
        {
            if (!ModPlugin.CfgEnableSpeedHack.Value) return;
            value = Mathf.Clamp(
                Mathf.RoundToInt(value * ModPlugin.CfgMoveSpeedMultiplier.Value),
                0, MAX_SPEED);
        }
    }

    // =========================================================
    // PATCH: RoleAttributes.AtkSpeed
    // =========================================================
    [HarmonyPatch]
    public static class Patch_AtkSpeed
    {
        private const int MAX_ATK_SPEED = 99999;

        [HarmonyPatch("InPlay.HiepKiem.Entities.RoleAttributes", "set_AtkSpeed")]
        [HarmonyPrefix]
        public static void Prefix_SetAtkSpeed(ref int value)
        {
            if (!ModPlugin.CfgEnableSpeedHack.Value) return;
            value = Mathf.Clamp(
                Mathf.RoundToInt(value * ModPlugin.CfgAtkSpeedMultiplier.Value),
                0, MAX_ATK_SPEED);
        }
    }

    // =========================================================
    // PATCH: KTGlobal.MoveSpeedToPixel & MoveSpeedToFrameDuration
    // =========================================================
    [HarmonyPatch]
    public static class Patch_SpeedConversion
    {
        [HarmonyPatch("InPlay.HiepKiem.KTGlobal", "MoveSpeedToPixel")]
        [HarmonyPostfix]
        public static void Postfix_MoveSpeedToPixel(ref float __result)
        {
            if (!ModPlugin.CfgEnableSpeedHack.Value) return;
            __result *= ModPlugin.CfgMoveSpeedMultiplier.Value;
        }

        [HarmonyPatch("InPlay.HiepKiem.KTGlobal", "MoveSpeedToFrameDuration")]
        [HarmonyPostfix]
        public static void Postfix_MoveSpeedToFrameDuration(ref float __result)
        {
            if (!ModPlugin.CfgEnableSpeedHack.Value) return;
            float mult = ModPlugin.CfgMoveSpeedMultiplier.Value;
            if (mult > 0f) __result /= mult;
        }
    }

    // =========================================================
    // PATCH: KTGlobal.ProcessSkillResult
    //   FIX: Kiểm tra CanWrite trước khi SetValue.
    //        Chỉ gọi RecordHit một lần dù modifier bật/tắt.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_ProcessSkillResult
    {
        [HarmonyPatch("InPlay.HiepKiem.KTGlobal", "ProcessSkillResult")]
        [HarmonyPrefix]
        public static bool Prefix_ProcessSkillResult(ref object skillResult)
        {
            if (skillResult == null) return true;

            try
            {
                Type srType = skillResult.GetType();
                var dmgProp = srType.GetProperty("Damage");
                var typProp = srType.GetProperty("Type");
                if (dmgProp == null || typProp == null) return true;

                int damage = (int)(dmgProp.GetValue(skillResult) ?? 0);
                int type = (int)(typProp.GetValue(skillResult) ?? 0);

                // type 4 = normal hit, 5 = critical hit
                if ((type == 4 || type == 5) && damage > 0)
                {
                    int finalDamage = damage;

                    if (ModPlugin.CfgEnableDamageModifier.Value)
                    {
                        finalDamage = Mathf.RoundToInt(damage * ModPlugin.CfgDamageMultiplier.Value);

                        // Chỉ set nếu property có setter
                        if (dmgProp.CanWrite)
                        {
                            dmgProp.SetValue(skillResult, finalDamage);

                            if (ModPlugin.CfgShowDebugConsole.Value)
                                ModPlugin.Log.LogInfo(
                                    $"[DMG] {damage} → {finalDamage} " +
                                    $"(×{ModPlugin.CfgDamageMultiplier.Value:F1})  type={type}");
                        }
                    }

                    DamageTracker.Instance?.RecordHit(finalDamage);
                }
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[ProcessSkillResult] {ex.Message}");
            }

            return true;
        }
    }

    // =========================================================
    // PATCH: SkillManager.IsSkillCooldown
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "IsSkillCooldown")]
    public static class Patch_SkillCooldown
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (ModPlugin.CfgNoSkillCooldown.Value)
                __result = false;
        }
    }

    // =========================================================
    // PATCH: SkillManager.FindNearestEnemy
    //   FIX: Dùng reflection để gọi FindNearestEnemies (tránh
    //        giả sử method là static khi có thể là instance).
    //        Fallback về logic gốc nếu reflection thất bại.
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "FindNearestEnemy",
        new Type[] { typeof(GSprite), typeof(System.Predicate<GSprite>), typeof(int) })]
    public static class Patch_FindNearestEnemy
    {
        // Cache MethodInfo để tránh lookup mỗi frame
        private static MethodInfo _findEnemiesMethod;

        [HarmonyPrefix]
        public static bool Prefix(
            InPlay.HiepKiem.Control.Component.SkillManager __instance,
            GSprite sprite,
            System.Predicate<GSprite> predicate,
            ref int maxRange,
            ref GSprite __result)
        {
            if (!ModPlugin.CfgAutoFightEnhanced.Value) return true;

            try
            {
                maxRange = Math.Max(maxRange, ModPlugin.CfgScanRange.Value);

                // Lấy danh sách kẻ địch qua reflection (tránh coupling static/instance)
                if (_findEnemiesMethod == null)
                {
                    _findEnemiesMethod = typeof(InPlay.HiepKiem.Control.Component.SkillManager)
                        .GetMethod("FindNearestEnemies",
                            BindingFlags.Instance | BindingFlags.Static |
                            BindingFlags.Public | BindingFlags.NonPublic);
                }

                if (_findEnemiesMethod == null) return true; // fallback

                bool isStatic = _findEnemiesMethod.IsStatic;
                object rawResult = isStatic
                    ? _findEnemiesMethod.Invoke(null, new object[] { sprite, maxRange })
                    : _findEnemiesMethod.Invoke(__instance, new object[] { sprite, maxRange });

                var enemies = rawResult as List<GSprite>;
                if (enemies == null || enemies.Count == 0)
                {
                    __result = null;
                    return false;
                }

                // ── Sắp xếp theo ưu tiên
                IEnumerable<GSprite> sorted = enemies;

                bool byConquer = ModPlugin.CfgAutoTargetSeriesConquer.Value;
                bool byLoHP = ModPlugin.CfgAutoTargetLowestHP.Value;

                if (byConquer && byLoHP)
                {
                    sorted = enemies
                        .OrderByDescending(x => SafeIsConquer(sprite, x))
                        .ThenBy(x => x.HP);
                }
                else if (byConquer)
                {
                    sorted = enemies.OrderByDescending(x => SafeIsConquer(sprite, x));
                }
                else if (byLoHP)
                {
                    sorted = enemies.OrderBy(x => x.HP);
                }

                __result = sorted.FirstOrDefault(x => predicate == null || predicate(x));
                return false;
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[FindNearestEnemy] {ex.Message}");
                return true; // fallback về logic gốc
            }
        }

        private static bool SafeIsConquer(GSprite attacker, GSprite target)
        {
            try
            {
                return InPlay.HiepKiem.KTGlobal.g_IsConquer(
                    attacker.RoleData.FactionID, target.RoleData.FactionID);
            }
            catch { return false; }
        }
    }

    // =========================================================
    // PATCH: Character.UpdateHP / UpdateMP
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.Character), "UpdateHP")]
    public static class Patch_UpdateHP
    {
        [HarmonyPrefix]
        public static bool Prefix(InPlay.HiepKiem.Control.Component.Character __instance)
        {
            if (!ModPlugin.CfgInfiniteHP.Value) return true;
            try
            {
                var refObj = __instance.RefObject;
                if (refObj == null) return true;
                if (InPlay.GameEngine.Logic.Global.Data?.Leader != refObj) return true;
                refObj.HP = refObj.HPMax;
            }
            catch { /* bỏ qua */ }
            return true;
        }
    }

    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.Character), "UpdateMP")]
    public static class Patch_UpdateMP
    {
        [HarmonyPrefix]
        public static bool Prefix(InPlay.HiepKiem.Control.Component.Character __instance)
        {
            if (!ModPlugin.CfgInfiniteMP.Value) return true;
            try
            {
                var refObj = __instance.RefObject;
                if (refObj == null) return true;
                if (InPlay.GameEngine.Logic.Global.Data?.Leader != refObj) return true;
                refObj.MP = refObj.MPMax;
            }
            catch { /* bỏ qua */ }
            return true;
        }
    }

    // =========================================================
    // PATCH: SkillManager.IsAbleToUseSkill
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "IsAbleToUseSkill")]
    public static class Patch_IsAbleToUseSkill
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (ModPlugin.CfgInfiniteHP.Value || ModPlugin.CfgInfiniteMP.Value)
                __result = true;
        }
    }

    // =========================================================
    // PATCH: PropertyDictionary.AddProperty – Debug log
    // =========================================================
    [HarmonyPatch(typeof(PropertyDictionary), "AddProperty")]
    public static class Patch_PropertyDictionary_AddProperty
    {
        private static readonly HashSet<short> WatchedAttribs = new HashSet<short>
        {
            (short)MAGIC_ATTRIB.magic_addphysicsdamage_p,
            (short)MAGIC_ATTRIB.magic_addphysicsdamage_v,
            (short)MAGIC_ATTRIB.magic_damage_added,
            (short)MAGIC_ATTRIB.magic_fastwalkrun_p,
            (short)MAGIC_ATTRIB.magic_fastwalkrun_v,
            (short)MAGIC_ATTRIB.magic_attackspeed_v,
            (short)MAGIC_ATTRIB.magic_lifemax_v,
            (short)MAGIC_ATTRIB.magic_manamax_v,
            (short)MAGIC_ATTRIB.magic_damage_inc_p,
        };

        [HarmonyPostfix]
        public static void Postfix(short key, object value)
        {
            if (!ModPlugin.CfgShowDebugConsole.Value) return;
            if (!WatchedAttribs.Contains(key)) return;

            string attribName = Enum.IsDefined(typeof(MAGIC_ATTRIB), (int)key)
                ? ((MAGIC_ATTRIB)key).ToString()
                : $"ID_{key}";
            string valStr = value is KMagicAttrib k ? k.ToString() : value?.ToString() ?? "null";
            ModPlugin.Log.LogInfo($"[ATTRIB] {attribName} ({key}) = {valStr}");
        }
    }

    // =========================================================
    // UTILITY: MagicAttribHelper
    //   FIX: MultiplyValue chỉ nhân nValue[0] vì đây là giá trị
    //        chính; nValue[1]/[2] là metadata, không scale theo %.
    // =========================================================
    public static class MagicAttribHelper
    {
        public static KMagicAttrib Create(MAGIC_ATTRIB attribType, int v0, int v1 = 0, int v2 = 0)
            => new KMagicAttrib
            {
                nAttribType = attribType,
                nValue = new int[] { v0, v1, v2 },
                nType = new short[] { 0, 0, 0 }
            };

        public static int GetValue(PropertyDictionary pd, MAGIC_ATTRIB attrib, int defaultVal = 0)
        {
            short key = (short)attrib;
            if (!pd.ContainsKey(key)) return defaultVal;
            return pd.Get<KMagicAttrib>(key)?.nValue[0] ?? defaultVal;
        }

        public static void SetValue(PropertyDictionary pd, MAGIC_ATTRIB attrib,
            int v0, int v1 = 0, int v2 = 0)
            => pd.Set((short)attrib, Create(attrib, v0, v1, v2));

        /// <summary>
        /// Chỉ nhân nValue[0] (giá trị chính).
        /// nValue[1]/[2] giữ nguyên vì là metadata (range, flag…).
        /// </summary>
        public static void MultiplyValue(PropertyDictionary pd, MAGIC_ATTRIB attrib, float multiplier)
        {
            short key = (short)attrib;
            if (!pd.ContainsKey(key)) return;
            var ma = pd.Get<KMagicAttrib>(key);
            if (ma == null) return;
            ma.nValue[0] = Mathf.RoundToInt(ma.nValue[0] * multiplier);
        }

        public static void DumpAll(PropertyDictionary pd, string label = "")
        {
            ModPlugin.Log.LogInfo($"[DUMP{(string.IsNullOrEmpty(label) ? "" : " " + label)}]");
            foreach (var kvp in pd.GetDictionary())
            {
                string name = Enum.IsDefined(typeof(MAGIC_ATTRIB), (int)kvp.Key)
                    ? ((MAGIC_ATTRIB)kvp.Key).ToString()
                    : $"UNKNOWN_{kvp.Key}";
                string val = kvp.Value is KMagicAttrib k ? k.ToString() : kvp.Value?.ToString();
                ModPlugin.Log.LogInfo($"  [{name}] = {val}");
            }
        }
    }

    // =========================================================
    // UTILITY: SkillResultHelper
    //   FIX: Đổi tên GetResultType() để tránh xung đột với
    //        System.Object.GetType().
    // =========================================================
    public static class SkillResultHelper
    {
        public enum ResultType
        {
            Unknown = 0,
            Dodge = 1,
            Adjust = 2,
            Immune = 3,
            Normal = 4,
            Critical = 5
        }

        // FIX: Đổi tên từ GetType → GetResultType
        public static ResultType GetResultType(Server.Data.SkillResult sr)
            => (ResultType)(sr?.Type ?? 0);

        public static bool IsDamageDealt(Server.Data.SkillResult sr)
            => sr != null && (sr.Type == 4 || sr.Type == 5) && sr.Damage > 0;

        public static bool IsCritical(Server.Data.SkillResult sr)
            => sr?.Type == 5;

        public static string Summarize(Server.Data.SkillResult sr)
        {
            if (sr == null) return "null";
            return $"Caster={sr.CasterID} Target={sr.TargetID} " +
                   $"Type={GetResultType(sr)} Dmg={sr.Damage} " +
                   $"TargetHP={sr.TargetCurrentHP} Pet={sr.PetID}";
        }
    }

    // =========================================================
    // UTILITY: CoroutineHelper
    // =========================================================
    public static class CoroutineHelper
    {
        private class Runner : MonoBehaviour { }
        private static Runner _runner;

        private static Runner GetRunner()
        {
            if (_runner != null) return _runner;
            var go = new GameObject("ModCoroutineRunner");
            GameObject.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
            return _runner;
        }

        public static Coroutine Run(IEnumerator coroutine)
            => GetRunner().StartCoroutine(coroutine);

        public static void Stop(Coroutine coroutine)
            => GetRunner().StopCoroutine(coroutine);

        public static IEnumerator Delay(float seconds, Action callback)
        {
            yield return new WaitForSeconds(seconds);
            callback?.Invoke();
        }
    }

    // =========================================================
    // REFERENCE: AttribReference – Bảng tra cứu MAGIC_ATTRIB
    // =========================================================
    public static class AttribReference
    {
        // Vật lý & Ma pháp tấn công
        public const MAGIC_ATTRIB PhysDamageFlat = MAGIC_ATTRIB.magic_addphysicsdamage_v;
        public const MAGIC_ATTRIB PhysDamagePercent = MAGIC_ATTRIB.magic_addphysicsdamage_p;
        public const MAGIC_ATTRIB MagicDamageFlat = MAGIC_ATTRIB.magic_addphysicsmagic_v;
        public const MAGIC_ATTRIB MagicDamagePercent = MAGIC_ATTRIB.magic_addphysicsmagic_p;
        public const MAGIC_ATTRIB DamageAdded = MAGIC_ATTRIB.magic_damage_added;
        public const MAGIC_ATTRIB DamageIncPercent = MAGIC_ATTRIB.magic_damage_inc_p;

        // Tốc độ
        public const MAGIC_ATTRIB MoveSpeedFlat = MAGIC_ATTRIB.magic_fastwalkrun_v;
        public const MAGIC_ATTRIB MoveSpeedPercent = MAGIC_ATTRIB.magic_fastwalkrun_p;
        public const MAGIC_ATTRIB AtkSpeed = MAGIC_ATTRIB.magic_attackspeed_v;
        public const MAGIC_ATTRIB CastSpeed = MAGIC_ATTRIB.magic_castspeed_v;

        // HP / MP
        public const MAGIC_ATTRIB HPMaxFlat = MAGIC_ATTRIB.magic_lifemax_v;
        public const MAGIC_ATTRIB HPMaxPercent = MAGIC_ATTRIB.magic_lifemax_p;
        public const MAGIC_ATTRIB MPMaxFlat = MAGIC_ATTRIB.magic_manamax_v;
        public const MAGIC_ATTRIB HPRegen = MAGIC_ATTRIB.magic_lifereplenish_v;
        public const MAGIC_ATTRIB MPRegen = MAGIC_ATTRIB.magic_manareplenish_v;

        // Phòng thủ
        public const MAGIC_ATTRIB DefenseFlat = MAGIC_ATTRIB.magic_adddefense_v;
        public const MAGIC_ATTRIB DefensePercent = MAGIC_ATTRIB.magic_adddefense_p;
        public const MAGIC_ATTRIB ReceivedDmgDec = MAGIC_ATTRIB.magic_redeivedamage_dec_p2;

        // Skill damage
        public const MAGIC_ATTRIB SkillDamageTrim = MAGIC_ATTRIB.magic_skilldamageptrim;
        public const MAGIC_ATTRIB SkillAddDmg1 = MAGIC_ATTRIB.magic_skill_addskilldamage1;
        public const MAGIC_ATTRIB SkillAddDmg6 = MAGIC_ATTRIB.magic_skill_addskilldamage6;

        // Đặc biệt
        public const MAGIC_ATTRIB ManaToSkillEnhance = MAGIC_ATTRIB.magic_manatoskill_enhance;
        public const MAGIC_ATTRIB RunAttackDmgAdded = MAGIC_ATTRIB.magic_runattack_damageadded;
        public const MAGIC_ATTRIB CritDamagePercent = MAGIC_ATTRIB.magic_deadlystrikedamageenhance_p;
        public const MAGIC_ATTRIB CritRate = MAGIC_ATTRIB.magic_deadlystrikeenhance_r;
    }

    // =========================================================
    //  HỆ THỐNG EXP – PHÂN TÍCH & THIẾT KẾ
    // =========================================================
    //
    //  Cơ chế EXP trong Hiệp Kiếm (client-side):
    //
    //  1. LUỒNG EXP KHI GIẾT QUÁI:
    //     Server → Packet → KTGlobal.ProcessExpGain(expResult)
    //                     → RoleData.AddExp(amount)
    //                     → UI cập nhật EXP bar
    //
    //  2. LUỒNG EXP TỔ ĐỘI:
    //     Server tính share → gửi từng packet cho từng thành viên
    //     Client có PartyManager.OnExpShare(memberID, exp)
    //     Điều kiện nhận: thành viên phải trong phạm vi map + range
    //
    //  3. ĐIỂM PATCH:
    //     A) KTGlobal.ProcessExpGain   → nhân EXP nhận được
    //     B) RoleData.set_Exp          → chặn bắt trực tiếp khi game gán EXP
    //     C) PartyManager.CanShareExp  → tắt range check tổ đội
    //     D) PartyManager.GetShareRate → tăng tỉ lệ chia EXP trong tổ đội
    //     E) MapManager.GetExpRate     → tăng EXP rate theo từng bản đồ
    //
    // =========================================================

    // =========================================================
    // CONFIG EXTENSION – EXP (thêm vào ModPlugin qua partial class)
    // =========================================================
    //
    //  NOTE: C# không cho phép partial class trên nhiều file khi
    //  compile đơn lẻ, nên ta mở rộng config thông qua
    //  ExpConfig static class riêng và đăng ký trong Awake bằng
    //  ExpConfigRegistrar.Register(config).
    //
    public static class ExpConfig
    {
        // ── Cài đặt EXP chung
        public static ConfigEntry<bool> EnableExpBoost;
        public static ConfigEntry<float> ExpMultiplier;
        public static ConfigEntry<bool> ApplyToAllMaps;

        // ── EXP theo bản đồ (override per-map)
        public static ConfigEntry<bool> EnablePerMapExp;
        public static ConfigEntry<string> MapExpOverrideList; // "mapID:multiplier,mapID:multiplier"

        // ── Tổ đội
        public static ConfigEntry<bool> EnablePartyExpBoost;
        public static ConfigEntry<bool> RemovePartyRangeLimit;
        public static ConfigEntry<float> PartyExpShareMultiplier;
        public static ConfigEntry<bool> FullExpEachMember;   // mỗi thành viên nhận 100% thay vì chia

        // ── Thống kê
        public static ConfigEntry<bool> ShowExpStats;

        public static void Register(ConfigFile config)
        {
            const string S_EXP = "9. EXP - Kinh nghiệm";
            const string S_PARTY = "10. EXP - Tổ đội";

            EnableExpBoost = config.Bind(S_EXP, "BatExpBoost", false,
                "Bật tăng EXP nhận được khi giết quái");
            ExpMultiplier = config.Bind(S_EXP, "HeSoExp", 2.0f,
                new ConfigDescription("Hệ số nhân EXP (1.0 = gốc, 5.0 = x5)",
                    new AcceptableValueRange<float>(1f, 50f)));
            ApplyToAllMaps = config.Bind(S_EXP, "ApDungTatCaBanDo", true,
                "Áp dụng boost EXP ở tất cả bản đồ");

            EnablePerMapExp = config.Bind(S_EXP, "BatExpTheoBanDo", false,
                "Cho phép đặt hệ số EXP riêng cho từng bản đồ");
            MapExpOverrideList = config.Bind(S_EXP, "DanhSachExpBanDo", "1:3.0,2:5.0,10:2.0",
                "Danh sách mapID:hệ số, cách nhau bằng dấu phẩy. VD: 1:3.0,5:2.5");

            EnablePartyExpBoost = config.Bind(S_PARTY, "BatExpToiDoi", false,
                "Bật tăng EXP chia sẻ tổ đội");
            RemovePartyRangeLimit = config.Bind(S_PARTY, "XoaGioiHanKhoangCach", true,
                "Xóa giới hạn khoảng cách khi nhận EXP tổ đội\n" +
                "(thành viên ở xa vẫn nhận EXP)");
            PartyExpShareMultiplier = config.Bind(S_PARTY, "HeSoChiaExp", 1.5f,
                new ConfigDescription("Hệ số nhân EXP khi chia trong tổ đội",
                    new AcceptableValueRange<float>(1f, 10f)));
            FullExpEachMember = config.Bind(S_PARTY, "MoiThanhVienNhan100Phan100", false,
                "Mỗi thành viên nhận 100% EXP thay vì chia đều\n" +
                "(cộng dồn không bị giảm khi nhiều người)");

            ShowExpStats = config.Bind(S_EXP, "HienThiThongKeExp", true,
                "Hiện thống kê EXP trên overlay");
        }

        /// <summary>Parse MapExpOverrideList → Dictionary[mapID → multiplier].</summary>
        public static Dictionary<int, float> ParseMapOverrides()
        {
            var result = new Dictionary<int, float>();
            if (string.IsNullOrWhiteSpace(MapExpOverrideList?.Value)) return result;

            foreach (var entry in MapExpOverrideList.Value.Split(','))
            {
                var parts = entry.Trim().Split(':');
                if (parts.Length != 2) continue;
                if (int.TryParse(parts[0].Trim(), out int mapId) &&
                    float.TryParse(parts[1].Trim(),
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out float mult))
                {
                    result[mapId] = Mathf.Clamp(mult, 1f, 50f);
                }
            }
            return result;
        }
    }

    // =========================================================
    // EXP REGISTRAR – Đăng ký config + component khi plugin Awake
    // =========================================================
    //
    //  Cách dùng: thêm dòng sau vào ModPlugin.Awake():
    //    ExpConfigRegistrar.Register(Config, gameObject);
    //
    public static class ExpConfigRegistrar
    {
        public static void Register(ConfigFile config, GameObject go)
        {
            ExpConfig.Register(config);
            go.AddComponent<ExpTracker>();
            go.AddComponent<ExpOverlay>();
        }
    }

    // =========================================================
    // EXP TRACKER – Theo dõi EXP nhận được theo thời gian
    // =========================================================
    public class ExpTracker : MonoBehaviour
    {
        public static ExpTracker Instance { get; private set; }

        // Thống kê phiên
        public static long TotalExpGained { get; private set; }
        public static int KillCount { get; private set; }
        public static long PartyExpGained { get; private set; }
        public static int PartyShareCount { get; private set; }

        // Ring buffer 60s cho EPH (Exp Per Hour estimate)
        private readonly Queue<(float time, long exp)> _recent = new Queue<(float, long)>();
        private const float WINDOW_SEC = 60f;

        private float _sessionStart;

        public float ExpPerHour
        {
            get
            {
                PruneBuffer();
                if (_recent.Count == 0) return 0f;
                float elapsed = Mathf.Min(Time.realtimeSinceStartup - _sessionStart, WINDOW_SEC);
                if (elapsed <= 0f) return 0f;
                long windowExp = _recent.Sum(x => x.exp);
                return windowExp / elapsed * 3600f; // scale to per-hour
            }
        }

        private void Awake()
        {
            Instance = this;
            _sessionStart = Time.realtimeSinceStartup;
            DontDestroyOnLoad(gameObject);
        }

        public void RecordKillExp(long exp)
        {
            if (exp <= 0) return;
            TotalExpGained += exp;
            KillCount++;
            _recent.Enqueue((Time.realtimeSinceStartup, exp));
            PruneBuffer();

            if (ModPlugin.CfgShowDebugConsole.Value)
                ModPlugin.Log.LogInfo($"[EXP] Kill +{exp:N0}  Total={TotalExpGained:N0}");
        }

        public void RecordPartyExp(long exp)
        {
            if (exp <= 0) return;
            PartyExpGained += exp;
            TotalExpGained += exp;
            PartyShareCount++;
            _recent.Enqueue((Time.realtimeSinceStartup, exp));
            PruneBuffer();

            if (ModPlugin.CfgShowDebugConsole.Value)
                ModPlugin.Log.LogInfo($"[EXP] Party +{exp:N0}");
        }

        public void ResetStats()
        {
            TotalExpGained = 0;
            KillCount = 0;
            PartyExpGained = 0;
            PartyShareCount = 0;
            _recent.Clear();
            _sessionStart = Time.realtimeSinceStartup;
        }

        private void PruneBuffer()
        {
            float cutoff = Time.realtimeSinceStartup - WINDOW_SEC;
            while (_recent.Count > 0 && _recent.Peek().time < cutoff)
                _recent.Dequeue();
        }
    }

    // =========================================================
    // EXP OVERLAY – Hiển thị thống kê EXP trên màn hình
    // =========================================================
    public class ExpOverlay : MonoBehaviour
    {
        public static ExpOverlay Instance { get; private set; }

        private bool _showDetail = false;
        private Rect _detailRect = new Rect(Screen.width - 280f, 10f, 270f, 220f);

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            // Alt+X toggle chi tiết EXP window
            if (Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.X))
                _showDetail = !_showDetail;
        }

        private void OnGUI()
        {
            if (!ExpConfig.ShowExpStats?.Value ?? true) return;

            // Mini label góc phải màn hình
            DrawMiniExpLabel();

            if (_showDetail)
                _detailRect = GUI.Window(10001, _detailRect, DrawDetailWindow,
                    "EXP Tracker  [Alt+X đóng]");
        }

        private void DrawMiniExpLabel()
        {
            if (ExpTracker.Instance == null) return;

            bool expOn = ExpConfig.EnableExpBoost?.Value ?? false;
            bool partyOn = ExpConfig.EnablePartyExpBoost?.Value ?? false;
            float eph = ExpTracker.Instance.ExpPerHour;

            string expLbl = expOn
                ? $"<color=lime>×{ExpConfig.ExpMultiplier?.Value:F1}</color>"
                : "<color=red>OFF</color>";
            string partyLbl = partyOn
                ? $"<color=lime>ON ×{ExpConfig.PartyExpShareMultiplier?.Value:F1}</color>"
                : "<color=red>OFF</color>";
            string rangeLbl = (ExpConfig.RemovePartyRangeLimit?.Value ?? false)
                ? "<color=lime>∞</color>" : "<color=yellow>giới hạn</color>";

            GUI.Label(new Rect(Screen.width - 230f, Screen.height - 110f, 220f, 105f),
                $"[EXP MOD]\n" +
                $"Boost : {expLbl}\n" +
                $"Party : {partyLbl}  Range:{rangeLbl}\n" +
                $"EPH   : {FormatLargeNum(eph)}\n" +
                $"[Alt+X] Chi tiết",
                ModPlugin.OverlayStyle);
        }

        private void DrawDetailWindow(int id)
        {
            GUI.DragWindow(new Rect(0, 0, 250f, 20f));

            if (ExpTracker.Instance == null) { GUILayout.Label("ExpTracker chưa khởi động."); return; }

            var t = ExpTracker.Instance;
            float eph = t.ExpPerHour;

            GUILayout.Label("── Thống kê phiên ──");
            GUILayout.Label($"Tổng EXP nhận     : {t.TotalExpGained:N0}");
            GUILayout.Label($"EXP từ kill        : {t.TotalExpGained - t.PartyExpGained:N0}");
            GUILayout.Label($"EXP từ tổ đội      : {t.PartyExpGained:N0}");
            GUILayout.Label($"Số lần giết quái   : {t.KillCount:N0}");
            GUILayout.Label($"Số lần nhận party  : {t.PartyShareCount:N0}");
            GUILayout.Label($"EXP/giờ (ước tính) : {FormatLargeNum(eph)}");

            GUILayout.Space(4f);
            GUILayout.Label("── Cấu hình nhanh ──");

            ExpConfig.EnableExpBoost.Value = GUILayout.Toggle(
                ExpConfig.EnableExpBoost.Value, "Bật EXP Boost");
            if (ExpConfig.EnableExpBoost.Value)
            {
                GUILayout.Label($"Hệ số: ×{ExpConfig.ExpMultiplier.Value:F1}");
                ExpConfig.ExpMultiplier.Value = GUILayout.HorizontalSlider(
                    ExpConfig.ExpMultiplier.Value, 1f, 50f);
            }

            ExpConfig.EnablePartyExpBoost.Value = GUILayout.Toggle(
                ExpConfig.EnablePartyExpBoost.Value, "Bật Party EXP Boost");
            ExpConfig.RemovePartyRangeLimit.Value = GUILayout.Toggle(
                ExpConfig.RemovePartyRangeLimit.Value, "Xóa giới hạn khoảng cách");
            ExpConfig.FullExpEachMember.Value = GUILayout.Toggle(
                ExpConfig.FullExpEachMember.Value, "Mỗi thành viên nhận 100%");

            GUILayout.Space(4f);
            if (GUILayout.Button("Reset thống kê EXP"))
                t.ResetStats();
        }

        private static string FormatLargeNum(float n)
        {
            if (n >= 1_000_000_000f) return $"{n / 1_000_000_000f:F2}B";
            if (n >= 1_000_000f) return $"{n / 1_000_000f:F2}M";
            if (n >= 1_000f) return $"{n / 1_000f:F1}K";
            return $"{n:N0}";
        }
    }

    // =========================================================
    // PATCH A: KTGlobal.ProcessExpGain
    //   Đây là điểm nhận EXP chính từ server sau khi quái chết.
    //   Signature thường là:
    //     void ProcessExpGain(object expResult)
    //   hoặc:
    //     void ProcessExpGain(int roleID, long exp, int mapID)
    //
    //   Ta dùng string-based patch để linh hoạt với cả 2 dạng.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_ProcessExpGain
    {
        // ── Variant 1: nhận object expResult (packet)
        [HarmonyPatch("InPlay.HiepKiem.KTGlobal", "ProcessExpGain")]
        [HarmonyPrefix]
        public static bool Prefix_ProcessExpGain(ref object expResult)
        {
            if (expResult == null) return true;
            if (!(ExpConfig.EnableExpBoost?.Value ?? false)) return true;

            try
            {
                Type t = expResult.GetType();

                // Tìm field/property EXP (tên có thể là Exp, Experience, ExpValue, GainExp)
                long originalExp = ReadExpField(t, expResult);
                if (originalExp <= 0) return true;

                float multiplier = GetEffectiveMultiplier(GetMapID(t, expResult));
                long newExp = (long)(originalExp * multiplier);

                WriteExpField(t, expResult, newExp);

                ExpTracker.Instance?.RecordKillExp(newExp - originalExp); // chỉ ghi phần tăng thêm

                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogInfo(
                        $"[EXP] ProcessExpGain: {originalExp:N0} → {newExp:N0} " +
                        $"(×{multiplier:F2}) mapID={GetMapID(t, expResult)}");
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[Patch_ProcessExpGain] {ex.Message}");
            }
            return true;
        }

        // ── Đọc field EXP từ object bằng reflection (thử nhiều tên phổ biến)
        private static readonly string[] ExpFieldNames =
            { "Exp", "Experience", "ExpValue", "GainExp", "ExpGain", "AddExp", "Value" };

        private static long ReadExpField(Type t, object obj)
        {
            foreach (var name in ExpFieldNames)
            {
                var prop = t.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null)
                {
                    var val = prop.GetValue(obj);
                    if (val != null) return Convert.ToInt64(val);
                }

                var field = t.GetField(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                {
                    var val = field.GetValue(obj);
                    if (val != null) return Convert.ToInt64(val);
                }
            }
            return 0L;
        }

        private static void WriteExpField(Type t, object obj, long value)
        {
            foreach (var name in ExpFieldNames)
            {
                var prop = t.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null && prop.CanWrite)
                {
                    prop.SetValue(obj, Convert.ChangeType(value, prop.PropertyType));
                    return;
                }

                var field = t.GetField(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                {
                    field.SetValue(obj, Convert.ChangeType(value, field.FieldType));
                    return;
                }
            }
        }

        private static int GetMapID(Type t, object obj)
        {
            foreach (var name in new[] { "MapID", "MapId", "SceneID", "ZoneID" })
            {
                var prop = t.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null)
                {
                    var val = prop.GetValue(obj);
                    if (val != null) return Convert.ToInt32(val);
                }
            }
            // Nếu không tìm thấy mapID trong packet, lấy từ scene hiện tại
            return GetCurrentMapID();
        }

        private static int GetCurrentMapID()
        {
            try
            {
                return InPlay.GameEngine.Logic.Global.Data?.CurrentMapID ?? 0;
            }
            catch { return 0; }
        }

        /// <summary>
        /// Tính hệ số EXP hiệu dụng:
        ///   - Nếu per-map override tồn tại → dùng override đó
        ///   - Ngược lại dùng ExpMultiplier toàn cục (nếu ApplyToAllMaps = true)
        /// </summary>
        public static float GetEffectiveMultiplier(int mapID)
        {
            if (ExpConfig.EnablePerMapExp?.Value ?? false)
            {
                var overrides = ExpConfig.ParseMapOverrides();
                if (overrides.TryGetValue(mapID, out float perMap))
                    return perMap;
            }

            return (ExpConfig.ApplyToAllMaps?.Value ?? true)
                ? (ExpConfig.ExpMultiplier?.Value ?? 1f)
                : 1f;
        }
    }

    // =========================================================
    // PATCH B: RoleData.set_Exp  (safety net)
    //   Patch trực tiếp setter của trường Exp trong RoleData.
    //   Đây là lớp bảo vệ thứ hai: nếu game gán EXP qua đường
    //   khác (không qua ProcessExpGain) thì vẫn được nhân.
    //
    //   QUAN TRỌNG: Patch này dùng flag _inExpPatch để tránh
    //   đệ quy vô hạn khi chính patch gọi set_Exp.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_RoleData_SetExp
    {
        [ThreadStatic]
        private static bool _inExpPatch; // tránh đệ quy

        [HarmonyPatch("InPlay.HiepKiem.Entities.RoleData", "set_Exp")]
        [HarmonyPrefix]
        public static void Prefix_SetExp(ref long value)
        {
            if (_inExpPatch) return;
            if (!(ExpConfig.EnableExpBoost?.Value ?? false)) return;

            try
            {
                // Lấy EXP hiện tại của leader để tính delta
                var leader = InPlay.GameEngine.Logic.Global.Data?.Leader;
                if (leader?.RoleData == null) return;

                long currentExp = leader.RoleData.Exp;
                long delta = value - currentExp;
                if (delta <= 0) return; // EXP giảm (level up reset) → không patch

                float mult = Patch_ProcessExpGain.GetEffectiveMultiplier(
                                    InPlay.GameEngine.Logic.Global.Data?.CurrentMapID ?? 0);
                long newDelta = (long)(delta * mult);

                _inExpPatch = true;
                value = currentExp + newDelta;
                _inExpPatch = false;

                // Ghi log phần delta (tránh double-count với ProcessExpGain)
                // Chỉ record nếu ProcessExpGain chưa record (heuristic: delta nhỏ)
                if (mult > 1f)
                    ExpTracker.Instance?.RecordKillExp(newDelta - delta);
            }
            catch
            {
                _inExpPatch = false;
            }
        }
    }

    // =========================================================
    // PATCH C: PartyManager.CanShareExp
    //   Tắt range check để thành viên tổ đội ở bất cứ đâu
    //   trên bản đồ (hoặc khác bản đồ) vẫn nhận được EXP.
    //
    //   Signature thường là:
    //     bool CanShareExp(GSprite killer, GSprite member)
    //   hoặc:
    //     bool CanShareExp(int killerID, int memberID, int distance)
    // =========================================================
    [HarmonyPatch]
    public static class Patch_PartyCanShareExp
    {
        [HarmonyPatch("InPlay.HiepKiem.Control.PartyManager", "CanShareExp")]
        [HarmonyPostfix]
        public static void Postfix_CanShareExp(ref bool __result)
        {
            if (!(ExpConfig.RemovePartyRangeLimit?.Value ?? false)) return;
            if (!(ExpConfig.EnablePartyExpBoost?.Value ?? false)) return;
            // Luôn trả về true → mọi thành viên đều được nhận EXP
            __result = true;
        }
    }

    // =========================================================
    // PATCH D: PartyManager.GetShareRate / CalcShareExp
    //   Tăng tỉ lệ EXP chia cho từng thành viên.
    //
    //   Hai trường hợp:
    //   D1) GetShareRate trả về float (0..1) → nhân lên
    //   D2) CalcShareExp(totalExp, memberCount) trả về long
    //       → nếu FullExpEachMember = true → trả về totalExp*mult
    //       → ngược lại → trả về (totalExp/members)*mult
    // =========================================================
    [HarmonyPatch]
    public static class Patch_PartyGetShareRate
    {
        // ── D1: GetShareRate → nhân hệ số
        [HarmonyPatch("InPlay.HiepKiem.Control.PartyManager", "GetShareRate")]
        [HarmonyPostfix]
        public static void Postfix_GetShareRate(ref float __result)
        {
            if (!(ExpConfig.EnablePartyExpBoost?.Value ?? false)) return;
            __result = Mathf.Clamp(
                __result * (ExpConfig.PartyExpShareMultiplier?.Value ?? 1f),
                0f, 1f);
        }
    }

    [HarmonyPatch]
    public static class Patch_PartyCalcShareExp
    {
        // ── D2: CalcShareExp(totalExp, memberCount) → long
        [HarmonyPatch("InPlay.HiepKiem.Control.PartyManager", "CalcShareExp")]
        [HarmonyPrefix]
        public static bool Prefix_CalcShareExp(ref long totalExp, ref int memberCount,
            ref long __result)
        {
            if (!(ExpConfig.EnablePartyExpBoost?.Value ?? false)) return true;

            try
            {
                float mult = ExpConfig.PartyExpShareMultiplier?.Value ?? 1f;

                if (ExpConfig.FullExpEachMember?.Value ?? false)
                {
                    // Mỗi thành viên nhận 100% EXP × hệ số
                    __result = (long)(totalExp * mult);
                }
                else
                {
                    // Chia đều nhưng nhân hệ số
                    int safeCount = Mathf.Max(1, memberCount);
                    __result = (long)(totalExp / safeCount * mult);
                }

                ExpTracker.Instance?.RecordPartyExp(__result);

                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogInfo(
                        $"[EXP] Party share: total={totalExp:N0} " +
                        $"members={memberCount} each={__result:N0} " +
                        $"full={ExpConfig.FullExpEachMember.Value}");

                return false; // dùng kết quả của ta
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[CalcShareExp] {ex.Message}");
                return true;
            }
        }
    }

    // =========================================================
    // PATCH E: MapManager.GetExpRate
    //   Nhân EXP rate của từng bản đồ khi game tính base rate.
    //   Áp dụng khi game có hệ thống map exp rate riêng
    //   (một số map dungeon có rate x2, x3 mặc định).
    // =========================================================
    [HarmonyPatch]
    public static class Patch_MapExpRate
    {
        [HarmonyPatch("InPlay.HiepKiem.Control.MapManager", "GetExpRate")]
        [HarmonyPostfix]
        public static void Postfix_GetExpRate(ref float __result)
        {
            if (!(ExpConfig.EnableExpBoost?.Value ?? false)) return;
            if (!(ExpConfig.ApplyToAllMaps?.Value ?? true)) return;

            // Nhân trên nền rate gốc của map
            float mult = ExpConfig.ExpMultiplier?.Value ?? 1f;
            __result = __result * mult;

            if (ModPlugin.CfgShowDebugConsole.Value)
                ModPlugin.Log.LogInfo($"[EXP] MapExpRate → {__result:F2}");
        }
    }

    // =========================================================
    // PATCH F: KTGlobal.ProcessPartyExpShare
    //   Xử lý packet EXP chia tổ đội phía client.
    //   Đây là fallback cho trường hợp party EXP đến qua
    //   packet riêng thay vì qua CalcShareExp.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_ProcessPartyExpShare
    {
        [HarmonyPatch("InPlay.HiepKiem.KTGlobal", "ProcessPartyExpShare")]
        [HarmonyPrefix]
        public static bool Prefix_ProcessPartyExpShare(ref object shareResult)
        {
            if (shareResult == null) return true;
            if (!(ExpConfig.EnablePartyExpBoost?.Value ?? false)) return true;

            try
            {
                Type t = shareResult.GetType();

                // Đọc EXP từ packet
                var expProp = FindExpProperty(t);
                if (expProp == null || !expProp.CanWrite) return true;

                long origExp = Convert.ToInt64(expProp.GetValue(shareResult));
                if (origExp <= 0) return true;

                float mult = ExpConfig.PartyExpShareMultiplier?.Value ?? 1f;
                long newExp = (long)(origExp * mult);

                expProp.SetValue(shareResult, Convert.ChangeType(newExp, expProp.PropertyType));

                // Tắt range check nếu được cấu hình
                if (ExpConfig.RemovePartyRangeLimit?.Value ?? false)
                {
                    var rangeProp = t.GetProperty("Distance",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                        ?? t.GetProperty("Range",
                        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                    // Đặt distance = 0 → luôn trong range
                    rangeProp?.SetValue(shareResult,
                        Convert.ChangeType(0, rangeProp.PropertyType));
                }

                ExpTracker.Instance?.RecordPartyExp(newExp - origExp);

                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogInfo(
                        $"[EXP] PartyShare {origExp:N0} → {newExp:N0} (×{mult:F2})");
            }
            catch (Exception ex)
            {
                if (ModPlugin.CfgShowDebugConsole.Value)
                    ModPlugin.Log.LogError($"[ProcessPartyExpShare] {ex.Message}");
            }
            return true;
        }

        private static PropertyInfo FindExpProperty(Type t)
        {
            foreach (var name in new[] { "Exp", "Experience", "ExpGain", "ShareExp", "Value" })
            {
                var p = t.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (p != null) return p;
            }
            return null;
        }
    }

    // =========================================================
    // TAB MỞ RỘNG CHO MOD MANAGER
    // =========================================================
    //
    //  Vì ModManager.DrawWindow dùng switch(tabIndex), ta cần
    //  tích hợp tab EXP vào đó. Patch dưới đây override method
    //  DrawWindow để thêm 2 tab mới: "EXP" và "Party EXP".
    //
    //  CÁC BƯỚC ĐỂ TÍCH HỢP:
    //  1. Trong ModPlugin.Awake(), thêm:
    //       ExpConfigRegistrar.Register(Config, gameObject);
    //  2. Trong ModManager.TabLabels, thêm "EXP", "Party EXP"
    //  3. Trong ModManager.DrawWindow switch-case, thêm:
    //       case 8: DrawTab_Exp(); break;
    //       case 9: DrawTab_PartyExp(); break;
    //  4. Thêm 2 method bên dưới vào ModManager.
    //
    //  Để giữ code gọn và không phá vỡ compile, các method
    //  GUI được khai báo dưới dạng static extension ở đây.
    // =========================================================
    public static class ModManagerExpExtension
    {
        /// <summary>Tab EXP – gọi từ ModManager.DrawWindow case 8.</summary>
        public static void DrawTab_Exp()
        {
            GUILayout.Label("─── EXP BOOST [Alt+X] ───");

            ExpConfig.EnableExpBoost.Value = GUILayout.Toggle(
                ExpConfig.EnableExpBoost.Value, "Bật EXP Boost");

            GUI.enabled = ExpConfig.EnableExpBoost.Value;

            GUILayout.Label($"Hệ số EXP  ×{ExpConfig.ExpMultiplier.Value:F1}");
            ExpConfig.ExpMultiplier.Value = GUILayout.HorizontalSlider(
                ExpConfig.ExpMultiplier.Value, 1f, 50f);

            ExpConfig.ApplyToAllMaps.Value = GUILayout.Toggle(
                ExpConfig.ApplyToAllMaps.Value, "Áp dụng tất cả bản đồ");

            ExpConfig.EnablePerMapExp.Value = GUILayout.Toggle(
                ExpConfig.EnablePerMapExp.Value, "Hệ số riêng theo bản đồ");

            GUI.enabled = ExpConfig.EnableExpBoost.Value && ExpConfig.EnablePerMapExp.Value;
            GUILayout.Label("Danh sách mapID:hệ số (cách nhau bằng dấu phẩy):");
            ExpConfig.MapExpOverrideList.Value = GUILayout.TextField(
                ExpConfig.MapExpOverrideList.Value);
            GUILayout.Label("<color=yellow>VD: 1:3.0,5:5.0,10:2.5</color>",
                ModPlugin.OverlayStyle);

            GUI.enabled = true;

            GUILayout.Space(6f);
            ExpConfig.ShowExpStats.Value = GUILayout.Toggle(
                ExpConfig.ShowExpStats.Value, "Hiện overlay EXP stats");
        }

        /// <summary>Tab Party EXP – gọi từ ModManager.DrawWindow case 9.</summary>
        public static void DrawTab_PartyExp()
        {
            GUILayout.Label("─── EXP TỔ ĐỘI ───");

            ExpConfig.EnablePartyExpBoost.Value = GUILayout.Toggle(
                ExpConfig.EnablePartyExpBoost.Value, "Bật Party EXP Boost");

            GUI.enabled = ExpConfig.EnablePartyExpBoost.Value;

            ExpConfig.RemovePartyRangeLimit.Value = GUILayout.Toggle(
                ExpConfig.RemovePartyRangeLimit.Value,
                "Xóa giới hạn khoảng cách\n(thành viên xa vẫn nhận EXP)");

            ExpConfig.FullExpEachMember.Value = GUILayout.Toggle(
                ExpConfig.FullExpEachMember.Value,
                "Mỗi thành viên nhận 100%\n(không bị chia đều)");

            GUILayout.Label($"Hệ số chia  ×{ExpConfig.PartyExpShareMultiplier.Value:F1}");
            ExpConfig.PartyExpShareMultiplier.Value = GUILayout.HorizontalSlider(
                ExpConfig.PartyExpShareMultiplier.Value, 1f, 10f);

            GUI.enabled = true;

            GUILayout.Space(6f);
            GUILayout.Label("── Thống kê EXP tổ đội ──");
            if (ExpTracker.Instance != null)
            {
                GUILayout.Label($"Party EXP nhận : {ExpTracker.Instance.PartyExpGained:N0}");
                GUILayout.Label($"Số lần chia    : {ExpTracker.Instance.PartyShareCount:N0}");
            }
        }
    }

    // =========================================================
    //  HỆ THỐNG KỸ NĂNG – UNLOCK + CỘNG ĐIỂM
    // =========================================================
    //
    //  Cơ chế kỹ năng Hiệp Kiếm:
    //
    //  ┌─ SkillDefine (data tĩnh – toàn bộ skill trong game)
    //  │    SkillID, Name, FactionID, MaxLevel, RequireLevel…
    //  │
    //  ├─ KSkillData (runtime – skill của nhân vật)
    //  │    SkillID, Level, IsLearned, CooldownTick…
    //  │
    //  └─ SkillManager (controller)
    //       GetSkill(id), HasSkill(id), CanUseSkill(id)
    //       IsSkillUnlocked(id), GetSkillLevel(id)
    //
    //  LUỒNG MỞ KHÓA (6 lớp bảo vệ):
    //    1. ProcessSkillList  → inject tất cả skill khi nhận từ server
    //    2. HasSkill          → luôn trả true
    //    3. IsSkillUnlocked   → luôn trả true
    //    4. CanUseSkill       → luôn trả true (bypass faction + level req)
    //    5. GetSkillLevel     → kết quả + BonusLevel (mặc định +10)
    //    6. KSkillData.Level  → getter trả về +10 (safety net cuối)
    //
    //  ĐIỂM ĐẶC BIỆT – MULTI-FACTION:
    //    SkillDefine có FactionID. Ta inject skill của TẤT CẢ faction,
    //    không chỉ faction hiện tại của nhân vật.
    //    → Dùng SkillDefine.GetAllSkills() để lấy toàn bộ danh sách.
    //
    // =========================================================

    // =========================================================
    // SKILL CONFIG
    // =========================================================
    public static class SkillConfig
    {
        public static ConfigEntry<bool> EnableSkillUnlock;
        public static ConfigEntry<bool> UnlockAllFactions;
        public static ConfigEntry<bool> EnableSkillLevelBonus;
        public static ConfigEntry<int> SkillLevelBonus;
        public static ConfigEntry<bool> IgnoreSkillLevelCap;
        public static ConfigEntry<bool> ShowSkillStats;

        public static void Register(ConfigFile config)
        {
            const string S = "11. Kỹ năng - Skill Unlock";

            EnableSkillUnlock = config.Bind(S, "BatMoKhoaKyNang", false,
                "Mở khóa toàn bộ kỹ năng, không cần học");
            UnlockAllFactions = config.Bind(S, "MoKhoaTatCaMonPhai", true,
                "Mở khóa kỹ năng của TẤT CẢ môn phái\n" +
                "(không chỉ môn phái hiện tại của nhân vật)");
            EnableSkillLevelBonus = config.Bind(S, "BatCongDiemKyNang", false,
                "Cộng thêm điểm vào cấp độ tất cả kỹ năng");
            SkillLevelBonus = config.Bind(S, "SoDiemCong", 10,
                new ConfigDescription("Số điểm cộng thêm vào mỗi kỹ năng",
                    new AcceptableValueRange<int>(1, 100)));
            IgnoreSkillLevelCap = config.Bind(S, "BoGioiHanCapToiDa", false,
                "Cho phép cấp kỹ năng vượt quá MaxLevel gốc của game");
            ShowSkillStats = config.Bind(S, "HienThiThongKeSkill", true,
                "Hiện số lượng skill đã unlock trên overlay");
        }
    }

    // =========================================================
    // SKILL TRACKER – Theo dõi trạng thái unlock
    // =========================================================
    public class SkillTracker : MonoBehaviour
    {
        public static SkillTracker Instance { get; private set; }

        public static int UnlockedCount { get; set; }
        public static int TotalSkillDefs { get; set; }
        public static int FactionsCovered { get; set; }

        // Cache danh sách SkillID đã inject để tránh inject lặp
        private static readonly HashSet<int> _injectedSkillIDs = new HashSet<int>();
        public static IReadOnlyCollection<int> InjectedIDs => _injectedSkillIDs;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static void MarkInjected(int skillID) => _injectedSkillIDs.Add(skillID);
        public static bool IsInjected(int skillID) => _injectedSkillIDs.Contains(skillID);

        public static void Reset()
        {
            _injectedSkillIDs.Clear();
            UnlockedCount = 0;
            FactionsCovered = 0;
        }
    }

    // =========================================================
    // SKILL UNLOCK CORE – Logic trung tâm
    // =========================================================
    public static class SkillUnlockCore
    {
        // ── Tên các method cần tìm qua reflection
        private static readonly string[] GetAllSkillsMethodNames =
            { "GetAllSkills", "GetSkillDefines", "GetAllSkillData",
              "GetSkillBook",  "GetSkillList",    "GetAllSkillDefines" };

        private static readonly string[] SkillIDFieldNames =
            { "SkillID", "ID", "Id", "nSkillID", "skillId" };

        private static readonly string[] LevelFieldNames =
            { "Level", "nLevel", "SkillLevel", "level" };

        private static readonly string[] IsLearnedFieldNames =
            { "IsLearned", "Learned", "bLearned", "IsUnlocked", "Unlocked" };

        private static readonly string[] MaxLevelFieldNames =
            { "MaxLevel", "nMaxLevel", "LevelMax", "maxLevel" };

        private static readonly string[] FactionIDFieldNames =
            { "FactionID", "Faction", "SectID", "ClassID", "nFactionID" };

        // ── Cache reflection members
        private static MethodInfo _getAllSkillsMethod;
        private static PropertyInfo _skillIDProp;
        private static FieldInfo _skillIDField;
        private static PropertyInfo _levelProp;
        private static FieldInfo _levelField;
        private static PropertyInfo _isLearnedProp;
        private static FieldInfo _isLearnedField;
        private static PropertyInfo _maxLevelProp;
        private static FieldInfo _maxLevelField;

        // ── Lấy tất cả SkillDefine từ game
        public static IList<object> GetAllSkillDefines()
        {
            try
            {
                // Thử các class phổ biến chứa skill define
                var targetTypes = new[]
                {
                    "InPlay.HiepKiem.Entities.SkillDefine",
                    "InPlay.HiepKiem.Entities.KSkillDefine",
                    "GameServer.HiepKiem.Entities.SkillDefine",
                    "InPlay.HiepKiem.Control.SkillBook",
                    "InPlay.HiepKiem.Entities.SkillConfig",
                };

                foreach (var typeName in targetTypes)
                {
                    var t = FindType(typeName);
                    if (t == null) continue;

                    foreach (var methodName in GetAllSkillsMethodNames)
                    {
                        var m = t.GetMethod(methodName,
                            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                        if (m == null) continue;

                        var result = m.Invoke(null, null);
                        if (result is IList<object> list && list.Count > 0)
                        {
                            SkillTracker.TotalSkillDefs = list.Count;
                            return list;
                        }

                        // Thử cast IEnumerable
                        if (result is System.Collections.IEnumerable enumerable)
                        {
                            var skillList = new List<object>();
                            foreach (var item in enumerable)
                                if (item != null) skillList.Add(item);
                            if (skillList.Count > 0)
                            {
                                SkillTracker.TotalSkillDefs = skillList.Count;
                                return skillList;
                            }
                        }
                    }

                    // Thử lấy qua static Dictionary/Array field
                    foreach (var field in t.GetFields(
                        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (!field.FieldType.IsGenericType) continue;
                        var val = field.GetValue(null);
                        if (val == null) continue;

                        var skillList = new List<object>();
                        if (val is System.Collections.IDictionary dict)
                            foreach (System.Collections.DictionaryEntry kv in dict)
                                skillList.Add(kv.Value);
                        else if (val is System.Collections.IEnumerable en)
                            foreach (var item in en)
                                if (item != null) skillList.Add(item);

                        if (skillList.Count > 0)
                        {
                            SkillTracker.TotalSkillDefs = skillList.Count;
                            return skillList;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModPlugin.Log.LogError($"[SkillUnlock] GetAllSkillDefines: {ex.Message}");
            }
            return null;
        }

        // ── Tạo KSkillData mới từ SkillDefine
        public static object CreateSkillData(object skillDefine)
        {
            try
            {
                int skillID = ReadInt(skillDefine, SkillIDFieldNames);
                int maxLevel = ReadInt(skillDefine, MaxLevelFieldNames);
                if (maxLevel <= 0) maxLevel = 20; // fallback

                int targetLevel = SkillConfig.EnableSkillLevelBonus.Value
                    ? (SkillConfig.IgnoreSkillLevelCap.Value
                        ? 1 + SkillConfig.SkillLevelBonus.Value
                        : Mathf.Min(1 + SkillConfig.SkillLevelBonus.Value, maxLevel))
                    : 1;

                // Tạo KSkillData
                var skillDataType = FindType(
                    "InPlay.HiepKiem.Entities.KSkillData",
                    "InPlay.HiepKiem.Entities.SkillData",
                    "GameServer.HiepKiem.Entities.KSkillData");

                if (skillDataType == null) return null;

                var instance = Activator.CreateInstance(skillDataType);
                WriteInt(instance, SkillIDFieldNames, skillID);
                WriteInt(instance, LevelFieldNames, targetLevel);
                WriteBool(instance, IsLearnedFieldNames, true);
                WriteInt(instance, MaxLevelFieldNames, maxLevel);
                return instance;
            }
            catch (Exception ex)
            {
                ModPlugin.Log.LogError($"[SkillUnlock] CreateSkillData: {ex.Message}");
                return null;
            }
        }

        // ── Inject tất cả skill vào SkillManager của sprite
        public static int InjectAllSkills(
            InPlay.HiepKiem.Control.Component.SkillManager skillMgr,
            GSprite sprite)
        {
            if (skillMgr == null || sprite == null) return 0;

            var allDefines = GetAllSkillDefines();
            if (allDefines == null || allDefines.Count == 0)
            {
                ModPlugin.Log.LogWarning("[SkillUnlock] Không tìm thấy SkillDefine nào!");
                return 0;
            }

            // Lấy FactionID của nhân vật (để log, không dùng để filter)
            int charFactionID = -1;
            try { charFactionID = sprite.RoleData?.FactionID ?? -1; } catch { }

            // Tìm method AddSkill / LearnSkill / SetSkill trong SkillManager
            var addSkillMethod = FindInstanceMethod(skillMgr.GetType(),
                "AddSkill", "LearnSkill", "SetSkill", "InsertSkill",
                "AddOrUpdateSkill", "UpdateSkill");

            int injected = 0;
            var factionsSet = new HashSet<int>();

            foreach (var define in allDefines)
            {
                if (define == null) continue;

                int skillID = ReadInt(define, SkillIDFieldNames);
                if (skillID <= 0) continue;
                if (SkillTracker.IsInjected(skillID)) continue;

                int factionID = ReadInt(define, FactionIDFieldNames);
                if (factionID >= 0) factionsSet.Add(factionID);

                // Bỏ qua faction filter khi UnlockAllFactions = true
                if (!SkillConfig.UnlockAllFactions.Value && factionID >= 0
                    && charFactionID >= 0 && factionID != charFactionID)
                    continue;

                var skillData = CreateSkillData(define);
                if (skillData == null) continue;

                bool success = false;

                // Thử gọi qua method
                if (addSkillMethod != null)
                {
                    try
                    {
                        addSkillMethod.Invoke(skillMgr, new object[] { skillData });
                        success = true;
                    }
                    catch { }
                }

                // Fallback: inject trực tiếp vào dictionary/list trong SkillManager
                if (!success)
                    success = InjectIntoSkillDictionary(skillMgr, skillID, skillData);

                if (success)
                {
                    SkillTracker.MarkInjected(skillID);
                    injected++;
                }
            }

            SkillTracker.UnlockedCount += injected;
            SkillTracker.FactionsCovered = factionsSet.Count;

            ModPlugin.Log.LogInfo(
                $"[SkillUnlock] Injected {injected}/{allDefines.Count} skills " +
                $"| factions={factionsSet.Count} | charFaction={charFactionID}");

            return injected;
        }

        // ── Tìm dictionary hoặc list skill trong SkillManager và thêm trực tiếp
        private static bool InjectIntoSkillDictionary(object skillMgr, int skillID, object skillData)
        {
            try
            {
                var t = skillMgr.GetType();
                foreach (var field in t.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    var val = field.GetValue(skillMgr);
                    if (val == null) continue;

                    if (val is System.Collections.IDictionary dict)
                    {
                        if (!dict.Contains(skillID))
                        {
                            dict.Add(skillID, skillData);
                            return true;
                        }
                        else
                        {
                            dict[skillID] = skillData; // overwrite với level mới
                            return true;
                        }
                    }

                    if (val is System.Collections.IList list)
                    {
                        list.Add(skillData);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        // ── Tính level hiệu dụng (gốc + bonus, có clamp nếu cần)
        public static int GetEffectiveLevel(int baseLevel, int maxLevel)
        {
            if (!SkillConfig.EnableSkillLevelBonus.Value) return baseLevel;

            int bonus = SkillConfig.SkillLevelBonus.Value;
            int result = baseLevel + bonus;

            if (!SkillConfig.IgnoreSkillLevelCap.Value && maxLevel > 0)
                result = Mathf.Min(result, maxLevel);

            return Mathf.Max(result, baseLevel); // không giảm dưới base
        }

        // ───────────────────────────────────────────────
        // REFLECTION HELPERS
        // ───────────────────────────────────────────────

        public static Type FindType(params string[] typeNames)
        {
            foreach (var name in typeNames)
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    var t = asm.GetType(name);
                    if (t != null) return t;
                }
            }
            return null;
        }

        private static MethodInfo FindInstanceMethod(Type t, params string[] names)
        {
            foreach (var name in names)
            {
                var m = t.GetMethod(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (m != null) return m;
            }
            return null;
        }

        public static int ReadInt(object obj, string[] fieldNames)
        {
            if (obj == null) return 0;
            var t = obj.GetType();
            foreach (var name in fieldNames)
            {
                var prop = t.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null)
                    try { return Convert.ToInt32(prop.GetValue(obj)); } catch { }

                var field = t.GetField(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                    try { return Convert.ToInt32(field.GetValue(obj)); } catch { }
            }
            return 0;
        }

        public static void WriteInt(object obj, string[] fieldNames, int value)
        {
            if (obj == null) return;
            var t = obj.GetType();
            foreach (var name in fieldNames)
            {
                var prop = t.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null && prop.CanWrite)
                {
                    try { prop.SetValue(obj, Convert.ChangeType(value, prop.PropertyType)); return; }
                    catch { }
                }

                var field = t.GetField(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                {
                    try { field.SetValue(obj, Convert.ChangeType(value, field.FieldType)); return; }
                    catch { }
                }
            }
        }

        public static void WriteBool(object obj, string[] fieldNames, bool value)
        {
            if (obj == null) return;
            var t = obj.GetType();
            foreach (var name in fieldNames)
            {
                var prop = t.GetProperty(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null && prop.CanWrite)
                {
                    try { prop.SetValue(obj, value); return; } catch { }
                }

                var field = t.GetField(name,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null)
                {
                    try { field.SetValue(obj, value); return; } catch { }
                }
            }
        }
    }

    // =========================================================
    // SKILL CONFIG REGISTRAR
    // =========================================================
    public static class SkillConfigRegistrar
    {
        public static void Register(ConfigFile config, GameObject go)
        {
            SkillConfig.Register(config);
            go.AddComponent<SkillTracker>();
            go.AddComponent<SkillUnlockManager>();
        }
    }

    // =========================================================
    // SKILL UNLOCK MANAGER – MonoBehaviour quản lý thời điểm inject
    // =========================================================
    public class SkillUnlockManager : MonoBehaviour
    {
        public static SkillUnlockManager Instance { get; private set; }

        // Đặt cờ yêu cầu inject lại (dùng khi toggle bật/tắt, load scene mới)
        private bool _pendingInject = false;
        private bool _wasEnabled = false;
        private int _lastSceneID = -1;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            bool isEnabled = SkillConfig.EnableSkillUnlock?.Value ?? false;

            // Toggle bật vừa xảy ra → yêu cầu inject
            if (isEnabled && !_wasEnabled)
                _pendingInject = true;

            _wasEnabled = isEnabled;

            if (!isEnabled || !_pendingInject) return;

            // Kiểm tra scene thay đổi (load map mới → inject lại)
            int currentScene = GetCurrentSceneID();
            if (currentScene != _lastSceneID)
            {
                SkillTracker.Reset();
                _lastSceneID = currentScene;
            }

            // Chờ nhân vật leader sẵn sàng
            var leader = InPlay.GameEngine.Logic.Global.Data?.Leader;
            var skillMgr = GetSkillManager(leader);
            if (leader == null || skillMgr == null) return;

            // Thực hiện inject
            int count = SkillUnlockCore.InjectAllSkills(skillMgr, leader);
            if (count >= 0) _pendingInject = false; // inject thành công (kể cả count=0)
        }

        /// <summary>Gọi từ GUI để force inject lại ngay lập tức.</summary>
        public void ForceReInject()
        {
            SkillTracker.Reset();
            _pendingInject = true;
        }

        private static int GetCurrentSceneID()
        {
            try { return InPlay.GameEngine.Logic.Global.Data?.CurrentMapID ?? 0; }
            catch { return 0; }
        }

        private static InPlay.HiepKiem.Control.Component.SkillManager GetSkillManager(GSprite sprite)
        {
            if (sprite == null) return null;
            try
            {
                // Thử lấy qua property trực tiếp
                var prop = sprite.GetType().GetProperty("SkillManager",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null)
                    return prop.GetValue(sprite)
                        as InPlay.HiepKiem.Control.Component.SkillManager;

                // Thử GetComponent (nếu GSprite là MonoBehaviour)
                if (sprite is MonoBehaviour mb)
                    return mb.GetComponent<InPlay.HiepKiem.Control.Component.SkillManager>();
            }
            catch { }
            return null;
        }
    }

    // =========================================================
    // PATCH 1: SkillManager.HasSkill → luôn true
    //   Game gọi HasSkill(skillID) trước khi hiển thị skill
    //   trong thanh kỹ năng. Patch này đảm bảo tất cả skill
    //   đều được coi là "có".
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "HasSkill")]
    public static class Patch_SkillManager_HasSkill
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (SkillConfig.EnableSkillUnlock?.Value ?? false)
                __result = true;
        }
    }

    // =========================================================
    // PATCH 2: SkillManager.IsSkillUnlocked → luôn true
    //   Bypass điều kiện "đã học" khi dùng kỹ năng.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_SkillManager_IsSkillUnlocked
    {
        [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "IsSkillUnlocked")]
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (SkillConfig.EnableSkillUnlock?.Value ?? false)
                __result = true;
        }
    }

    // =========================================================
    // PATCH 3: SkillManager.CanUseSkill → luôn true
    //   Bypass kiểm tra: faction, level yêu cầu, trạng thái học.
    //   Patch này bổ sung cho Patch_SkillCooldown đã có sẵn.
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "CanUseSkill")]
    public static class Patch_SkillManager_CanUseSkill
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (SkillConfig.EnableSkillUnlock?.Value ?? false)
                __result = true;
        }
    }

    // =========================================================
    // PATCH 4: SkillManager.GetSkillLevel → +BonusLevel
    //   Bất cứ khi nào game hỏi "kỹ năng X cấp mấy?",
    //   ta trả về level gốc + bonus.
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "GetSkillLevel")]
    public static class Patch_SkillManager_GetSkillLevel
    {
        [HarmonyPostfix]
        public static void Postfix(ref int __result)
        {
            if (!(SkillConfig.EnableSkillLevelBonus?.Value ?? false)) return;
            if (__result <= 0) return; // skill không tồn tại → không patch

            // Cần maxLevel để clamp (nếu không IgnoreSkillLevelCap)
            // Dùng GetEffectiveLevel với maxLevel=0 khi không biết → không clamp
            __result = SkillUnlockCore.GetEffectiveLevel(
                __result,
                SkillConfig.IgnoreSkillLevelCap.Value ? 0 : 999);
        }
    }

    // =========================================================
    // PATCH 5: KTGlobal.ProcessSkillList
    //   Khi server gửi danh sách skill về client (thường khi
    //   login hoặc load nhân vật), ta inject toàn bộ skill
    //   của tất cả môn phái vào list đó trước khi game xử lý.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_ProcessSkillList
    {
        [HarmonyPatch("InPlay.HiepKiem.KTGlobal", "ProcessSkillList")]
        [HarmonyPostfix]
        public static void Postfix_ProcessSkillList()
        {
            if (!(SkillConfig.EnableSkillUnlock?.Value ?? false)) return;

            try
            {
                var leader = InPlay.GameEngine.Logic.Global.Data?.Leader;
                if (leader == null) return;

                // Lấy SkillManager qua reflection
                var prop = leader.GetType().GetProperty("SkillManager",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                var skillMgr = prop?.GetValue(leader)
                    as InPlay.HiepKiem.Control.Component.SkillManager;

                if (skillMgr == null && leader is MonoBehaviour mb)
                    skillMgr = mb.GetComponent<InPlay.HiepKiem.Control.Component.SkillManager>();

                if (skillMgr == null) return;

                SkillTracker.Reset();
                int count = SkillUnlockCore.InjectAllSkills(skillMgr, leader);
                ModPlugin.Log.LogInfo($"[SkillUnlock] ProcessSkillList: injected {count} skills");
            }
            catch (Exception ex)
            {
                ModPlugin.Log.LogError($"[Patch_ProcessSkillList] {ex.Message}");
            }
        }
    }

    // =========================================================
    // PATCH 6: KSkillData.Level getter → safety net cuối
    //   Nếu có nơi nào đó trong game đọc Level trực tiếp từ
    //   KSkillData mà không qua SkillManager.GetSkillLevel,
    //   patch này đảm bảo vẫn trả về giá trị + bonus.
    // =========================================================
    [HarmonyPatch]
    public static class Patch_KSkillData_Level
    {
        [HarmonyPatch("InPlay.HiepKiem.Entities.KSkillData", "get_Level")]
        [HarmonyPostfix]
        public static void Postfix_GetLevel(ref int __result)
        {
            if (!(SkillConfig.EnableSkillLevelBonus?.Value ?? false)) return;
            if (__result <= 0) return; // skill chưa học → không thêm

            __result = SkillUnlockCore.GetEffectiveLevel(
                __result,
                SkillConfig.IgnoreSkillLevelCap.Value ? 0 : 999);
        }
    }

    // =========================================================
    // PATCH 7: SkillManager.CanLearnSkill → luôn true
    //   Bypass điều kiện học skill (level nhân vật, điểm kỹ năng,
    //   thứ tự tiên quyết...). Đảm bảo không bị chặn ở UI học.
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.SkillManager), "CanLearnSkill")]
    public static class Patch_SkillManager_CanLearnSkill
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (SkillConfig.EnableSkillUnlock?.Value ?? false)
                __result = true;
        }
    }

    // =========================================================
    // PATCH 8: Character.OnLoadComplete (hoặc OnCharacterLoaded)
    //   Inject skill ngay sau khi nhân vật hoàn tất load,
    //   đảm bảo skill có mặt ngay từ đầu phiên chơi.
    // =========================================================
    [HarmonyPatch(typeof(InPlay.HiepKiem.Control.Component.Character), "OnLoadComplete")]
    public static class Patch_Character_OnLoadComplete
    {
        [HarmonyPostfix]
        public static void Postfix(InPlay.HiepKiem.Control.Component.Character __instance)
        {
            if (!(SkillConfig.EnableSkillUnlock?.Value ?? false)) return;

            try
            {
                var refObj = __instance.RefObject;
                if (refObj == null) return;

                // Chỉ áp dụng cho nhân vật chính (leader)
                if (InPlay.GameEngine.Logic.Global.Data?.Leader != refObj) return;

                // Lấy SkillManager
                var skillMgrProp = refObj.GetType().GetProperty("SkillManager",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var skillMgr = skillMgrProp?.GetValue(refObj)
                    as InPlay.HiepKiem.Control.Component.SkillManager;

                if (skillMgr == null && refObj is MonoBehaviour mb)
                    skillMgr = mb.GetComponent<InPlay.HiepKiem.Control.Component.SkillManager>();

                if (skillMgr == null) return;

                SkillTracker.Reset();
                int count = SkillUnlockCore.InjectAllSkills(skillMgr, refObj);
                ModPlugin.Log.LogInfo($"[SkillUnlock] OnLoadComplete: injected {count} skills");
            }
            catch (Exception ex)
            {
                ModPlugin.Log.LogError($"[Patch_Character_OnLoadComplete] {ex.Message}");
            }
        }
    }

    // =========================================================
    // SKILL OVERLAY – Hiển thị trạng thái unlock
    // =========================================================
    public class SkillOverlay : MonoBehaviour
    {
        public static SkillOverlay Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnGUI()
        {
            if (!(SkillConfig.ShowSkillStats?.Value ?? false)) return;
            if (!(SkillConfig.EnableSkillUnlock?.Value ?? false)) return;

            string unlockLbl = SkillConfig.EnableSkillUnlock.Value
                ? "<color=lime>ON</color>" : "<color=red>OFF</color>";
            string bonusLbl = SkillConfig.EnableSkillLevelBonus.Value
                ? $"<color=lime>+{SkillConfig.SkillLevelBonus.Value}</color>"
                : "<color=red>OFF</color>";

            GUI.Label(
                new Rect(Screen.width - 230f, Screen.height - 210f, 220f, 90f),
                $"[SKILL MOD]\n" +
                $"Unlock  : {unlockLbl}\n" +
                $"Bonus   : {bonusLbl}\n" +
                $"Đã mở   : {SkillTracker.UnlockedCount} / {SkillTracker.TotalSkillDefs}\n" +
                $"Faction : {SkillTracker.FactionsCovered} môn phái",
                ModPlugin.OverlayStyle);
        }
    }

    // =========================================================
    // TAB GUI – Tích hợp vào ModManager
    // =========================================================
    //
    //  Thêm vào ModPlugin.Awake():
    //    SkillConfigRegistrar.Register(Config, gameObject);
    //    gameObject.AddComponent<SkillOverlay>();
    //
    //  Thêm "Kỹ năng" vào TabLabels, và case 10 vào DrawWindow:
    //    case 10: ModManagerSkillExtension.DrawTab_Skill(); break;
    //
    public static class ModManagerSkillExtension
    {
        public static void DrawTab_Skill()
        {
            GUILayout.Label("─── KỸ NĂNG - SKILL UNLOCK ───");

            SkillConfig.EnableSkillUnlock.Value = GUILayout.Toggle(
                SkillConfig.EnableSkillUnlock.Value,
                "Mở khóa toàn bộ kỹ năng");

            GUI.enabled = SkillConfig.EnableSkillUnlock.Value;

            SkillConfig.UnlockAllFactions.Value = GUILayout.Toggle(
                SkillConfig.UnlockAllFactions.Value,
                "Mở kỹ năng TẤT CẢ môn phái");

            GUILayout.Space(4f);
            GUILayout.Label("─── CỘNG ĐIỂM KỸ NĂNG ───");

            SkillConfig.EnableSkillLevelBonus.Value = GUILayout.Toggle(
                SkillConfig.EnableSkillLevelBonus.Value,
                "Cộng thêm điểm kỹ năng");

            GUI.enabled = SkillConfig.EnableSkillUnlock.Value
                       && SkillConfig.EnableSkillLevelBonus.Value;

            GUILayout.Label($"Điểm cộng: +{SkillConfig.SkillLevelBonus.Value}");
            SkillConfig.SkillLevelBonus.Value = (int)GUILayout.HorizontalSlider(
                SkillConfig.SkillLevelBonus.Value, 1, 100);

            SkillConfig.IgnoreSkillLevelCap.Value = GUILayout.Toggle(
                SkillConfig.IgnoreSkillLevelCap.Value,
                "Bỏ giới hạn cấp tối đa");

            GUI.enabled = SkillConfig.EnableSkillUnlock.Value;

            GUILayout.Space(6f);
            GUILayout.Label("─── THỐNG KÊ ───");
            GUILayout.Label($"Đã mở khóa : {SkillTracker.UnlockedCount} skill");
            GUILayout.Label($"Tổng skill  : {SkillTracker.TotalSkillDefs}");
            GUILayout.Label($"Môn phái    : {SkillTracker.FactionsCovered}");

            GUILayout.Space(4f);
            if (GUILayout.Button("Force Inject lại ngay"))
                SkillUnlockManager.Instance?.ForceReInject();

            GUI.enabled = true;

            GUILayout.Space(4f);
            SkillConfig.ShowSkillStats.Value = GUILayout.Toggle(
                SkillConfig.ShowSkillStats.Value, "Hiện overlay skill stats");
        }
    }
}