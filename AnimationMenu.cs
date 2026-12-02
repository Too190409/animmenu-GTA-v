using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using GTA;
using GTA.Native;
using GTA.Math;
using LemonUI;
using LemonUI.Menus;

namespace AnimationMenu
{
    public class AnimationMenuScript : Script
    {
        private readonly ObjectPool pool = new ObjectPool();
        private NativeMenu main;
        private Keys menuKey = Keys.F5, stopKey = Keys.X;
        private float npcRadius = 4f;
        private bool livingNpc = true, notifications = true;
        private Dictionary<string, object> data;
        private Ped lastNpc;
        private Prop currentProp;

        public AnimationMenuScript()
        {
            Interval = 0;
            LoadIni(); LoadData(); BuildMenu();
            KeyDown += OnKeyDown;
            Tick += OnTick;
            Aborted += (s, e) => { try { pool.HideAll(); } catch { } };
        }

        private string BaseDir { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts", "AnimationMenu"); } }
        private void LoadIni()
        {
            string path = Path.Combine(BaseDir, "Config", "AnimationMenu.ini");
            if (!File.Exists(path)) path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts", "AnimationMenu.ini");
            if (!File.Exists(path)) return;
            string section = "";
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim(); if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
                if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2); continue; }
                string[] kv = line.Split(new[] { '=' }, 2); if (kv.Length != 2) continue;
                string k = kv[0].Trim(), v = kv[1].Trim();
                if (section == "Keys") { Keys key; if (Enum.TryParse(v, true, out key)) { if (k == "MenuKey") menuKey = key; if (k == "StopKey") stopKey = key; } }
                if (section == "General") { float f; bool b; if (k == "NpcSearchRadius" && float.TryParse(v, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out f)) npcRadius = Math.Max(1f, f); if (k == "RequireLivingNpc" && bool.TryParse(v, out b)) livingNpc = b; if (k == "Notifications" && bool.TryParse(v, out b)) notifications = b; }
            }
        }

        private void LoadData()
        {
            string path = Path.Combine(BaseDir, "Data", "animations.json");
            if (!File.Exists(path)) path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "scripts", "animations.json");
            if (!File.Exists(path)) { Notify("Missing Data/animations.json"); data = new Dictionary<string, object>(); return; }
            data = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.Deserialize<Dictionary<string, object>>(File.ReadAllText(path));
        }

        private void BuildMenu()
        {
            main = new NativeMenu("ANIMATION MENU", "STORY MODE • LEMONUI"); pool.Add(main);
            AddCategory("Emotes", "Emotes", false);
            AddCategory("Prop Emotes", "PropEmotes", false);
            AddCategory("Dances", "Dances", false);
            AddCategory("Shared Emotes (NPC)", "Shared", true);
            AddCategory("Animal Emotes", "AnimalEmotes", false);
            AddCategory("Walkstyles", "Walks", false);
            AddCategory("Expressions", "Expressions", false);
            AddCategory("Exit Animations", "Exits", false);
            var stop = new NativeItem("Stop Animation", "Clear current animation and tasks.");
            stop.Activated += (s, e) => StopPlayer(); main.Add(stop);
        }

        private void AddCategory(string title, string key, bool shared)
        {
            object raw; if (data == null || !data.TryGetValue(key, out raw)) return;
            var entries = raw as Dictionary<string, object>; if (entries == null) return;
            var sub = new NativeMenu(title, "SELECT ANIMATION"); pool.Add(sub); main.AddSubMenu(sub);
            foreach (var pair in entries.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                var fields = pair.Value as Dictionary<string, object>; if (fields == null) continue;
                string a = Get(fields, "1"), b = Get(fields, "2"), label = Get(fields, "3");
                if (String.IsNullOrWhiteSpace(a) || String.IsNullOrWhiteSpace(b)) continue;
                string display = String.IsNullOrWhiteSpace(label) ? pair.Key : label;
                if (key == "Walks") { var item = new NativeItem(display, a); item.Activated += (s,e) => SetWalk(a); sub.Add(item); }
                else if (key == "Expressions") { var item = new NativeItem(display, a); item.Activated += (s,e) => SetExpression(a); sub.Add(item); }
                else if (shared) { string target = Get(fields, "4"); var item = new NativeItem(display, "Play paired animation with the nearest NPC."); item.Activated += (s,e) => PlaySharedNpc(a,b,target,entries); sub.Add(item); }
                else { bool loop = GetBool(fields, "AnimationOptions", "EmoteLoop"); var item = new NativeItem(display, pair.Key); item.Activated += (s,e) => PlayPlayer(a,b,loop, fields); sub.Add(item); }
            }
        }

        private void OnTick(object sender, EventArgs e) { pool.Process(); }
        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == menuKey) { main.Visible = !main.Visible; e.Handled = true; }
            if (e.KeyCode == stopKey) { StopPlayer(); e.Handled = true; }
        }

        private void PlayPlayer(string dict, string anim, bool loop, Dictionary<string, object> fields)
        {
            Ped p = Game.Player.Character; if (!p.Exists()) return;
            if (!LoadAnim(dict)) { Notify("Animation dictionary failed: " + dict); return; }
            StopProp();
            p.Task.PlayAnimation(dict, anim, 1.0f, -1, loop ? AnimationFlags.Loop : AnimationFlags.None);
            object rawOptions; var options = fields.TryGetValue("AnimationOptions", out rawOptions) ? rawOptions as Dictionary<string, object> : null;
            if (options != null) AttachProp(p, options);
        }

        private void AttachProp(Ped ped, Dictionary<string, object> options)
        {
            string modelName = Get(options, "Prop"); if (String.IsNullOrWhiteSpace(modelName)) return;
            Model model = new Model(modelName);
            if (!model.IsInCdImage || !model.IsValid) return;
            model.Request(5000); if (!model.IsLoaded) return;
            object boneValue; int bone = options.TryGetValue("PropBone", out boneValue) ? Convert.ToInt32(boneValue) : 0;
            object placementValue; var placement = options.TryGetValue("PropPlacement", out placementValue) ? placementValue as object[] : null;
            if (placement == null || placement.Length < 6) return;
            Vector3 pos = new Vector3(ToFloat(placement[0]), ToFloat(placement[1]), ToFloat(placement[2]));
            Vector3 rot = new Vector3(ToFloat(placement[3]), ToFloat(placement[4]), ToFloat(placement[5]));
            currentProp = World.CreateProp(model, ped.Position, false, false);
            if (currentProp != null && currentProp.Exists()) currentProp.AttachTo(ped.Bones[bone], pos, rot);
            model.MarkAsNoLongerNeeded();
        }
        private static float ToFloat(object value) { return Convert.ToSingle(value, System.Globalization.CultureInfo.InvariantCulture); }
        private void StopProp() { if (currentProp != null && currentProp.Exists()) currentProp.Delete(); currentProp = null; }

        private void PlaySharedNpc(string dict, string anim, string targetAnim, Dictionary<string, object> entries)
        {
            string npcDict = dict, npcAnim = anim;
            if (!String.IsNullOrWhiteSpace(targetAnim)) { object paired; if (entries.TryGetValue(targetAnim, out paired)) { var pairFields = paired as Dictionary<string, object>; if (pairFields != null) { npcDict = Get(pairFields, "1"); npcAnim = Get(pairFields, "2"); } } }
            Ped player = Game.Player.Character; Ped npc = FindNpc();
            if (npc == null || !npc.Exists()) { Notify("No nearby NPC found."); return; }
            if (!LoadAnim(dict) || !LoadAnim(npcDict)) { Notify("Shared animation dictionary failed to load."); return; }
            player.Task.ClearAll(); npc.Task.ClearAll();
            player.Task.PlayAnimation(dict, anim, 1.0f, -1, AnimationFlags.Loop);
            npc.Task.PlayAnimation(npcDict, npcAnim, 1.0f, -1, AnimationFlags.Loop);
            lastNpc = npc;
            Notify("Shared emote started with nearby NPC.");
        }

        private Ped FindNpc()
        {
            Ped player = Game.Player.Character; Ped best = null; float bestDist = npcRadius;
            foreach (Ped p in World.GetAllPeds())
            {
                if (!p.Exists() || p == player || p.IsPlayer || p.IsInVehicle()) continue;
                if (livingNpc && p.IsDead) continue;
                float d = p.Position.DistanceTo(player.Position);
                if (d < bestDist) { bestDist = d; best = p; }
            }
            return best;
        }

        private bool LoadAnim(string dict)
        {
            Function.Call(Hash.REQUEST_ANIM_DICT, dict);
            int until = Game.GameTime + 5000;
            while (!Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict) && Game.GameTime < until) Script.Yield();
            return Function.Call<bool>(Hash.HAS_ANIM_DICT_LOADED, dict);
        }
        private void StopPlayer() { StopProp(); if (Game.Player.Character.Exists()) Game.Player.Character.Task.ClearAll(); if (lastNpc != null && lastNpc.Exists()) lastNpc.Task.ClearAll(); lastNpc = null; }
        private void SetWalk(string clip) { Function.Call(Hash.REQUEST_ANIM_SET, clip); int until = Game.GameTime + 5000; while (!Function.Call<bool>(Hash.HAS_ANIM_SET_LOADED, clip) && Game.GameTime < until) Script.Yield(); if (Function.Call<bool>(Hash.HAS_ANIM_SET_LOADED, clip)) Function.Call(Hash.SET_PED_MOVEMENT_CLIPSET, Game.Player.Character, clip, 0.25f); }
        private void SetExpression(string mood) { Function.Call(Hash.SET_FACIAL_IDLE_ANIM_OVERRIDE, Game.Player.Character, mood, 0); }
        private static string Get(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) && v != null ? Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) : ""; }
        private static bool GetBool(Dictionary<string, object> d, string group, string key) { object v; var g = d.ContainsKey(group) ? d[group] as Dictionary<string, object> : null; return g != null && g.TryGetValue(key, out v) && v is bool && (bool)v; }
        private void Notify(string message) { if (notifications) GTA.UI.Screen.ShowSubtitle("~b~Animation Menu~s~: " + message, 3500); }
    }
}
