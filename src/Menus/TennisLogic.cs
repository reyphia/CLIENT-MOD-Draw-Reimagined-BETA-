using DuckGame;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml.Serialization;

namespace ModName.Menus
{
    // SERIAL
    [Serializable]
    public class TennisConfigData
    {
        public bool Enabled = true;
        public int WinGap = 2;
        public int Overtime = 0;

        public TennisConfigData() { } // empty file creation
    }

    public static class TennisSystem
    {
        public static TennisConfigData Config = new TennisConfigData();

        public static bool IsTennisActive = false;
        public static int OriginalLobbyWins = -1;

        public static bool SentOvertimeMessage = false;
        public static bool SentMatchPointMessage = false;
        public static int LastLeaderScore = -1;

        private static UIMenu _menu;
        private static bool _initialized = false;
        private static string _savePath;

        public static void Initialize()
        {
            if (_initialized) return;
            _initialized = true;

            // config save path
            _savePath = GetSavePath();
            LoadConfig();

            try
            {
                Harmony harmony = new Harmony("com.reyphia.tennis_draw_mode");
                harmony.PatchAll(Assembly.GetExecutingAssembly());
                DevConsole.Log("|LIME|Tennis Draw Mode: Initialized!");
            }
            catch (Exception ex)
            {
                DevConsole.Log("|RED|Tennis Init Error: " + ex.Message);
            }
        }

        private static string GetSavePath()
        {
            try
            {
                string dir = DuckFile.optionsDirectory;
                if (string.IsNullOrEmpty(dir)) dir = DuckFile.saveDirectory;
                if (string.IsNullOrEmpty(dir)) return "tennis_draw_config.xml";

                return Path.Combine(dir, "tennis_draw_config.xml");
            }
            catch
            {
                return "tennis_draw_config.xml";
            }
        }

        // CONFIG SAVE MODULE 
        public static void SaveConfig()
        {
            if (string.IsNullOrEmpty(_savePath)) _savePath = GetSavePath();

            try
            {
                using (StreamWriter writer = new StreamWriter(_savePath))
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(TennisConfigData));
                    serializer.Serialize(writer, Config);
                }
                DevConsole.Log("|LIME|[Tennis] Config saved to: " + _savePath);
            }
            catch (Exception ex)
            {
                DevConsole.Log("|RED|[Tennis] Save error: " + ex.Message);
            }
        }

        // config load logic
        public static void LoadConfig()
        {
            if (string.IsNullOrEmpty(_savePath)) _savePath = GetSavePath();

            try
            {
                if (File.Exists(_savePath))
                {
                    using (StreamReader reader = new StreamReader(_savePath))
                    {
                        XmlSerializer serializer = new XmlSerializer(typeof(TennisConfigData));
                        Config = (TennisConfigData)serializer.Deserialize(reader);
                    }
                    DevConsole.Log("|LIME|[Tennis] Config loaded!");
                }
                else
                {
                    DevConsole.Log("|GRAY|[Tennis] No config found, using defaults.");
                }
            }
            catch (Exception ex)
            {
                DevConsole.Log("|ORANGE|[Tennis] Load error (using defaults): " + ex.Message);
                Config = new TennisConfigData(); // Возврат к дефолтным значениям
            }
        }

        // MENU
        public static void ToggleMenu()
        {
            try
            {
                if (Level.current == null) return;

                
                if (MonoMain.pauseMenu == _menu && _menu != null)
                {
                    CloseMenu();
                    return;
                }

                
                bool isClient = Network.isActive && !Network.isServer;
                bool isMatch = !(Level.current is TeamSelect2);
                bool shouldLock = isClient || isMatch;

                string title = shouldLock ? "@LWING@DRAW SETTINGS (LOCKED)@RWING@" : "@LWING@DRAW SETTINGS@RWING@";

                _menu = new UIMenu(title, Layer.HUD.camera.width / 2f, Layer.HUD.camera.height / 2f, 260f, -1f, "@CANCEL@CLOSE", null);

                // elements
                var toggle = new UIMenuItemToggle("DRAW MODE", null, new FieldBinding(Config, "Enabled"));
                var gapItem = new UIMenuItemNumber("WIN GAP", null, new FieldBinding(Config, "WinGap", 1f, 10f, 1f), 1, default(Color));
                var otItem = new UIMenuItemNumber("OVERTIME", null, new FieldBinding(Config, "Overtime", 0f, 50f, 5f), 5, default(Color));

                
                if (shouldLock)
                {
                    toggle.mode = MenuItemMode.Disabled;
                    gapItem.mode = MenuItemMode.Disabled;
                    otItem.mode = MenuItemMode.Disabled;
                }

                _menu.Add(toggle, true);
                _menu.Add(gapItem, true);
                _menu.Add(otItem, true);

                
                if (shouldLock)
                {
                    if (isClient)
                    {
                        _menu.Add(new UIText("Only the host can change", Color.Gray, UIAlign.Center, 0f, null) { scale = new Vec2(0.5f) }, true);
                        _menu.Add(new UIText("these settings.", Color.Gray, UIAlign.Center, 0f, null) { scale = new Vec2(0.5f) }, true);
                    }
                    else if (isMatch)
                    {
                        _menu.Add(new UIText("Settings can only be changed", Color.Gray, UIAlign.Center, 0f, null) { scale = new Vec2(0.5f) }, true);
                        _menu.Add(new UIText("in the Lobby.", Color.Gray, UIAlign.Center, 0f, null) { scale = new Vec2(0.5f) }, true);
                    }
                }
                else
                {
                    _menu.Add(new UIText("Overtime adds extra points goal", Color.Gray, UIAlign.Center, 0f, null) { scale = new Vec2(0.5f) }, true);
                    _menu.Add(new UIText("after a tie occurs.", Color.Gray, UIAlign.Center, 0f, null) { scale = new Vec2(0.5f) }, true);
                }

                _menu.Add(new UIMenuItem("CLOSE", new UIMenuActionCallFunction(new UIMenuActionCallFunction.Function(CloseMenu)), UIAlign.Center), true);

                Level.Add(_menu);
                _menu.Open();
                MonoMain.pauseMenu = _menu;
                SFX.Play("pause", 0.6f);
            }
            catch (Exception ex)
            {
                DevConsole.Log("|RED|Menu Error: " + ex.Message);
            }
        }

        public static void CloseMenu()
        {
            try
            {
                if (_menu != null) _menu.Close();
                MonoMain.pauseMenu = null;
                SFX.Play("resume", 0.6f);

                
                if (Level.current is TeamSelect2)
                {
                    SaveConfig();

                    if (Network.isActive && Network.isServer)
                    {
                        Send.Message(new NMTennisSync(Config.Enabled, Config.WinGap, Config.Overtime), NetMessagePriority.ReliableOrdered);
                    }
                }
            }
            catch (Exception ex)
            {
                DevConsole.Log("|RED|Close Menu Error: " + ex.Message);
            }
        }

        public static void SendChatMessage(string text)
        {
            try
            {
                if (Network.isActive && Network.isServer)
                {
                    NMChatMessage packet = new NMChatMessage(DuckNetwork.localProfile, text, (ushort)DuckNetwork.core.chatIndex);
                    DuckNetwork.core.chatIndex++;
                    DuckNetwork.SendToEveryoneFiltered(packet);
                    DuckNetwork.ChatMessageReceived(packet, null);
                }
                else if (!Network.isActive)
                {
                    Profile p = Profiles.active.Count > 0 ? Profiles.active[0] : new Profile("System");
                    DuckNetwork.ChatMessageReceived(new NMChatMessage(p, text, 0), null);
                }
            }
            catch { }
        }

        public static void RestoreSpectators()
        {
            foreach (Profile p in DuckNetwork.profiles)
            {
                if (p.slotType == SlotType.Spectator && p.connection != null)
                {
                    if (p.connection == DuckNetwork.localConnection)
                        p.slotType = SlotType.Local;
                    else
                        p.slotType = SlotType.Open;
                }
            }
            DuckNetwork.ChangeSlotSettings();
        }

        public static void ResetToLobby()
        {
            IsTennisActive = false;
            OriginalLobbyWins = -1;
            ResetMatchFlags();
            GameMode.numMatchesPlayed = 0;
            RestoreSpectators();
        }

        public static void ResetForNewMatch()
        {
            IsTennisActive = false;
            if (OriginalLobbyWins > 0)
            {
                GameMode.winsPerSet = OriginalLobbyWins;
            }
            ResetMatchFlags();
        }

        private static void ResetMatchFlags()
        {
            SentOvertimeMessage = false;
            SentMatchPointMessage = false;
            LastLeaderScore = -1;
        }
    }

    // Open f10 menu patch
    [HarmonyPatch(typeof(MonoMain), "Update")]
    public static class KeyCheckPatch
    {
        public static void Postfix()
        {
            if (Keyboard.Pressed(Keys.F10)) TennisSystem.ToggleMenu();
        }
    }

    // NET CODE (YES I LOVE THIS SHITTT YEAAHH FINALLY AFTER ALL THIS HELL)
    public class NMTennisSync : NMEvent
    {
        public bool enabled;
        public int gap;
        public int overtime;

        public NMTennisSync() { }
        public NMTennisSync(bool e, int g, int o)
        {
            enabled = e;
            gap = g;
            overtime = o;
        }

        public override void Activate()
        {
            TennisSystem.Config.Enabled = this.enabled;
            TennisSystem.Config.WinGap = this.gap;
            TennisSystem.Config.Overtime = this.overtime;
            if (Level.current is TeamSelect2) SFX.Play("click");
        }
    }

    // FIX
    [HarmonyPatch(typeof(TeamSelect2), "Initialize")]
    public static class LobbyResetPatch
    {
        public static void Postfix()
        {
            TennisSystem.ResetToLobby();
        }
    }

    // FIX MESSAGE
    [HarmonyPatch(typeof(GameMode), "DoStart")]
    public static class ChatAnnouncementPatch
    {
        public static void Postfix()
        {
            if (!TennisSystem.Config.Enabled || !TennisSystem.IsTennisActive) return;
            if (Teams.active.Count < 2) return;

            int baseTarget = (TennisSystem.OriginalLobbyWins > 0) ? TennisSystem.OriginalLobbyWins : GameMode.winsPerSet;
            int finalTarget = baseTarget + TennisSystem.Config.Overtime;

            int leaderScore = -1;
            int secondScore = -1;
            Team leaderTeam = null;

            foreach (Team t in Teams.active)
            {
                if (t.score > leaderScore)
                {
                    secondScore = leaderScore;
                    leaderScore = t.score;
                    leaderTeam = t;
                }
                else if (t.score > secondScore)
                {
                    secondScore = t.score;
                }
            }

            int potentialScore = leaderScore + 1;
            bool potTarget = potentialScore >= finalTarget;
            bool potGap = (potentialScore - secondScore) >= TennisSystem.Config.WinGap;

            if (potTarget && potGap && leaderTeam != null)
            {
                TennisSystem.SendChatMessage($"|RED|MATCH POINT for {leaderTeam.currentDisplayName}!");
            }
        }
    }

    // MAIN LOGIC PATCH
    [HarmonyPatch(typeof(GameMode), "DoUpdate")]
    public static class TennisLogicPatch
    {
        public static void Prefix(GameMode __instance)
        {
            if (!TennisSystem.Config.Enabled) return;

            
            if (Teams.active.Count < 2)
            {
                if (TennisSystem.IsTennisActive)
                {
                    TennisSystem.IsTennisActive = false;
                    if (TennisSystem.OriginalLobbyWins > 0)
                        GameMode.winsPerSet = TennisSystem.OriginalLobbyWins;
                }
                return;
            }

            // Fix lobby reset
            if (Level.current is TeamSelect2)
            {
                TennisSystem.ResetToLobby();
                return;
            }

            if (!(Level.current is GameLevel) && !(Level.current is RockScoreboard)) return;

           
            int totalScore = 0;
            foreach (Team t in Teams.active) totalScore += t.score;

            if (totalScore == 0)
            {
                if (TennisSystem.OriginalLobbyWins != -1 && GameMode.winsPerSet != TennisSystem.OriginalLobbyWins)
                {
                    GameMode.winsPerSet = TennisSystem.OriginalLobbyWins;
                    TennisSystem.ResetForNewMatch();
                }
                return;
            }

            
            if (!TennisSystem.IsTennisActive)
            {
                if (GameMode.showdown)
                {
                    TennisSystem.IsTennisActive = true;
                    if (TennisSystem.OriginalLobbyWins == -1)
                        TennisSystem.OriginalLobbyWins = GameMode.winsPerSet;

                    int target = TennisSystem.OriginalLobbyWins + TennisSystem.Config.Overtime;
                    string msg = $"|ORANGE|OVERTIME! Target: {target} pts (+{TennisSystem.Config.WinGap} gap)";
                    if (!TennisSystem.SentOvertimeMessage)
                    {
                        TennisSystem.SendChatMessage(msg);
                        TennisSystem.SentOvertimeMessage = true;
                    }
                }
                else
                {
                    return;
                }
            }

            // Overtime module
            int baseTarget = (TennisSystem.OriginalLobbyWins > 0) ? TennisSystem.OriginalLobbyWins : GameMode.winsPerSet;
            int finalTarget = baseTarget + TennisSystem.Config.Overtime;

            int leaderScore = -1;
            int secondScore = -1;

            foreach (Team t in Teams.active)
            {
                if (t.score > leaderScore)
                {
                    secondScore = leaderScore;
                    leaderScore = t.score;
                }
                else if (t.score > secondScore)
                {
                    secondScore = t.score;
                }
            }

           
            if (TennisSystem.IsTennisActive && Network.isServer)
            {
                foreach (Profile p in DuckNetwork.profiles)
                {
                    if (p.connection != null && p.team != null && p.slotType != SlotType.Spectator)
                    {
                        if (p.team.score < secondScore)
                        {
                            p.slotType = SlotType.Spectator;
                            DuckNetwork.ChangeSlotSettings();
                            if (p.duck != null && !p.duck.dead)
                                p.duck.Kill(new DTDisconnect(p.duck));
                        }
                    }
                }
            }

            
            bool targetReached = leaderScore >= finalTarget;
            int gap = leaderScore - secondScore;
            bool gapReached = gap >= TennisSystem.Config.WinGap;
            bool canWin = targetReached && gapReached;

            FieldInfo doScoreField = typeof(GameMode).GetField("_doScore", BindingFlags.Instance | BindingFlags.NonPublic);

            if (!canWin)
            {
                
                GameMode.winsPerSet = leaderScore + 1;
                GameMode.numMatchesPlayed = 0;
                GameMode.showdown = false;

                if (doScoreField != null) doScoreField.SetValue(__instance, false);
            }
            else
            {
                
                GameMode.winsPerSet = leaderScore;
                GameMode.numMatchesPlayed = GameMode.roundsBetweenIntermission;

                if (doScoreField != null) doScoreField.SetValue(__instance, true);

                TennisSystem.IsTennisActive = false;
            }
        }
    }
}