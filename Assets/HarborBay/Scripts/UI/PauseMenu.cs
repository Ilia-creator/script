using UnityEngine;

namespace HarborBay
{
    /// <summary>Pause menu: Map (tap to set a waypoint), Missions, Crew, Shop, Settings, Save/Load.</summary>
    public class PauseMenu : MonoBehaviour
    {
        enum Tab { Map, Missions, Crew, Shop, Settings, Save }
        static readonly string[] TabNames = { "MAP", "MISSIONS", "CREW", "SHOP", "SETTINGS", "SAVE" };
        static readonly int[] EnginePrices = { 1000, 2000, 4000 };
        const int ArmorPrice = 300, SafehousePrice = 5000;

        Tab tab;
        GUIStyle title, label, labelSmall, button, tabStyle, tabActive;

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 48, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.55f, 0.75f) } };
            label = new GUIStyle(GUI.skin.label) { fontSize = 28, wordWrap = true, richText = true, normal = { textColor = Color.white } };
            labelSmall = new GUIStyle(label) { fontSize = 22 };
            button = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold, wordWrap = true };
            tabStyle = new GUIStyle(GUI.skin.button) { fontSize = 26, fontStyle = FontStyle.Bold };
            tabActive = new GUIStyle(tabStyle) { normal = { textColor = new Color(1f, 0.55f, 0.75f) } };
        }

        void Close()
        {
            GameSettings.Save();
            GameManager.Instance.SetPaused(false);
        }

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (!gm || !gm.Paused) return;
            GUI.depth = -10;
            GUI.matrix = Matrix4x4.Scale(new Vector3(MobileInput.GuiScale, MobileInput.GuiScale, 1f));
            Styles();
            float vw = MobileInput.VW, vh = MobileInput.VH;

            GUI.color = new Color(0.06f, 0.03f, 0.12f, 0.93f);
            GUI.DrawTexture(new Rect(0, 0, vw, vh), UITextures.White);
            GUI.color = Color.white;

            GUI.Label(new Rect(40, 24, 900, 70), "HARBOR BAY", title);
            if (GUI.Button(new Rect(vw - 280, 30, 240, 80), "RESUME", button)) { Close(); return; }

            float tw = (vw - 80) / TabNames.Length;
            for (int i = 0; i < TabNames.Length; i++)
                if (GUI.Button(new Rect(40 + i * tw, 120, tw - 10, 70), TabNames[i], (int)tab == i ? tabActive : tabStyle))
                {
                    if (tab == Tab.Settings) GameSettings.Save();
                    tab = (Tab)i;
                }

            var area = new Rect(40, 210, vw - 80, vh - 240);
            switch (tab)
            {
                case Tab.Map: MapTab(gm, area); break;
                case Tab.Missions: MissionsTab(gm, area); break;
                case Tab.Crew: CrewTab(gm, area); break;
                case Tab.Shop: ShopTab(gm, area); break;
                case Tab.Settings: SettingsTab(area); break;
                case Tab.Save: SaveTab(gm, area); break;
            }
        }

        void MapTab(GameManager gm, Rect area)
        {
            float size = area.height;
            var mapRect = new Rect(area.x, area.y, size, size);
            var c = new Vector2(30f, -20f);
            float mpp = 760f / size;
            HUD.DrawMap(mapRect, c, mpp, null, true);

            var e = Event.current;
            if (e.type == EventType.MouseDown && mapRect.Contains(e.mousePosition))
            {
                Vector3 w = HUD.MapToWorld(mapRect, c, mpp, e.mousePosition - mapRect.position);
                gm.CustomWaypoint = w;
                GameEvents.ShowToast("Waypoint set.", 1.2f);
                e.Use();
            }

            float x = area.x + size + 40, w2 = area.xMax - x;
            GUI.Label(new Rect(x, area.y, w2, 300),
                "Tap the map to set a waypoint. The GPS route appears on your minimap.\n\n" +
                "<color=#ff5fa0>●</color> Marisol mission   <color=#30e5ff>●</color> Dex mission\n" +
                "<color=#ffd040>●</color> Objective / waypoint\n" +
                "<color=#ff4d59>●</color> Hospital   <color=#4d80ff>●</color> Police   <color=#73ff59>●</color> Safehouse\n\n" +
                "<b>Neon Downtown</b> is open. The <b>Marsh</b> and <b>Airport</b> districts arrive in future updates.", label);
            if (GUI.Button(new Rect(x, area.y + 330, 360, 80), "Clear waypoint", button)) gm.CustomWaypoint = null;
        }

        void MissionsTab(GameManager gm, Rect area)
        {
            var mm = MissionManager.Instance;
            float rowH = Mathf.Min(78f, area.height / mm.Campaign.Count);
            for (int i = 0; i < mm.Campaign.Count; i++)
            {
                var m = mm.Campaign[i];
                var r = new Rect(area.x, area.y + i * rowH, area.width, rowH - 6);
                GUI.color = new Color(1f, 1f, 1f, 0.06f);
                GUI.DrawTexture(r, UITextures.White);
                GUI.color = Color.white;
                string who = m.Character < 0 ? "Both" : CharacterProfile.All[m.Character].Name.Split(' ')[0];
                string status = mm.Completed.Contains(m.Id) ? "<color=#73ff59>PASSED</color>" :
                    m.Playable ? "<color=#ffd040>AVAILABLE</color>" : "<color=#888>Coming in a future update</color>";
                GUI.Label(new Rect(r.x + 12, r.y + 4, r.width * 0.62f, rowH), $"<b>{i + 1}. {m.Title}</b>  <size=20>({who} · {m.Kind} · {m.District} · {Util.Money(m.Reward)})</size>\n<size=19>{m.Description}</size>", labelSmall);
                GUI.Label(new Rect(r.x + r.width * 0.64f, r.y + 14, 340, 40), status, label);
                if (m.Playable && !mm.Completed.Contains(m.Id) && mm.Active == null &&
                    GUI.Button(new Rect(r.xMax - 210, r.y + 6, 200, rowH - 18), "Set GPS", button))
                {
                    gm.CustomWaypoint = gm.City.MissionStart;
                    Close();
                }
            }
        }

        void CrewTab(GameManager gm, Rect area)
        {
            float colW = area.width / 2f - 20f;
            for (int i = 0; i < 2; i++)
            {
                var p = CharacterProfile.All[i];
                float x = area.x + i * (colW + 40f);
                bool active = gm.ActiveIndex == i;
                GUI.Label(new Rect(x, area.y, colW, 50), $"<size=38><b>{p.Name}</b></size> {(active ? "<color=#73ff59>(playing)</color>" : "")}", label);
                GUI.Label(new Rect(x, area.y + 50, colW, 40), $"<i>{p.Tagline}</i>", labelSmall);
                GUI.Label(new Rect(x, area.y + 92, colW, 220), p.Backstory, labelSmall);
                GUI.Label(new Rect(x, area.y + 300, colW, 90), "<b>Story:</b> " + p.Storyline, labelSmall);
                GUI.Label(new Rect(x, area.y + 390, colW, 90), $"<b>Special ability: {p.AbilityName}</b>\n{p.AbilityDescription}", labelSmall);

                GUI.Label(new Rect(x, area.y + 490, colW, 40), "<b>Outfits</b>", label);
                for (int o = 0; o < p.OutfitNames.Length; o++)
                {
                    string key = $"{i}-{o}";
                    bool owned = gm.OwnedOutfits.Contains(key);
                    bool wearing = gm.Outfits[i] == o;
                    string txt = wearing ? $"{p.OutfitNames[o]}\n(wearing)" : owned ? $"{p.OutfitNames[o]}\nWear" : $"{p.OutfitNames[o]}\nBuy {Util.Money(p.OutfitPrices[o])}";
                    var br = new Rect(x + o * (colW / 3f), area.y + 535, colW / 3f - 10, 100);
                    GUI.enabled = !wearing;
                    if (GUI.Button(br, txt, button))
                    {
                        if (owned || gm.Spend(p.OutfitPrices[o]))
                        {
                            gm.OwnedOutfits.Add(key);
                            gm.Outfits[i] = o;
                            gm.Protagonists[i].SetOutfit(o);
                        }
                    }
                    GUI.enabled = true;
                }
            }
        }

        void ShopTab(GameManager gm, Rect area)
        {
            GUI.Label(new Rect(area.x, area.y, area.width, 40),
                $"Wallet: <b>{Util.Money(gm.Money)}</b>   <size=20><color=#aaa>(In later updates these become shops you visit in the city.)</color></size>", label);
            float y = area.y + 60, bw = 380, bh = 96, gap = 16;
            int col = 0;
            void Item(string text, bool enabled, System.Action onClick)
            {
                GUI.enabled = enabled;
                if (GUI.Button(new Rect(area.x + col * (bw + gap), y, bw, bh), text, button)) onClick();
                GUI.enabled = true;
                col++;
                if (col == 3) { col = 0; y += bh + gap; }
            }

            foreach (var w in WeaponCatalog.All)
            {
                if (w.Melee) continue;
                bool owned = gm.OwnedWeapons.Contains(w.Name);
                Item(owned ? $"{w.Name}\nOwned · Equip" : $"{w.Name}\nBuy {Util.Money(w.Price)}", true, () =>
                {
                    if (!owned && !gm.Spend(w.Price)) return;
                    if (!owned) gm.OwnedWeapons.Add(w.Name);
                    gm.Player.Weapon.Equip(w.Name);
                    GameEvents.ShowToast(w.Name + " equipped.", 1.5f);
                });
            }
            Item($"Body Armor (+100)\nBuy {Util.Money(ArmorPrice)}", gm.Player.Health.Armor < 100f, () =>
            {
                if (gm.Spend(ArmorPrice)) gm.Player.Health.Armor = 100f;
            });
            if (gm.EngineUpgrade < EnginePrices.Length)
                Item($"Engine Upgrade {gm.EngineUpgrade + 1}/3\nBuy {Util.Money(EnginePrices[gm.EngineUpgrade])}", true, () =>
                {
                    if (gm.Spend(EnginePrices[gm.EngineUpgrade])) gm.EngineUpgrade++;
                });
            else Item("Engine Upgrade\nMAXED", false, null);
            Item(gm.HasSafehouse ? "Palm Court Safehouse\nOwned" : $"Palm Court Safehouse\nBuy {Util.Money(SafehousePrice)}", !gm.HasSafehouse, () =>
            {
                if (gm.Spend(SafehousePrice)) { gm.HasSafehouse = true; GameEvents.ShowToast("Safehouse bought. You'll wake up here instead of the hospital.", 3f); }
            });
        }

        void SettingsTab(Rect area)
        {
            float x = area.x, y = area.y, w = 620, lh = 90;
            float Slider(string name, float v, float min, float max)
            {
                GUI.Label(new Rect(x, y, w, 40), $"{name}: {v:0.00}", label);
                v = GUI.HorizontalSlider(new Rect(x, y + 46, w, 30), v, min, max);
                y += lh;
                return v;
            }
            bool Toggle(string name, bool v)
            {
                if (GUI.Button(new Rect(x, y, w, 70), $"{name}: {(v ? "ON" : "OFF")}", button)) v = !v;
                y += lh;
                return v;
            }

            GameSettings.LookSensitivity = Slider("Look sensitivity", GameSettings.LookSensitivity, 0.2f, 3f);
            GameSettings.InvertY = Toggle("Invert look Y", GameSettings.InvertY);
            GameSettings.TiltSteering = Toggle("Tilt steering", GameSettings.TiltSteering);
            GameSettings.ButtonScale = Slider("Button size", GameSettings.ButtonScale, 0.7f, 1.4f);
            GameSettings.ButtonOpacity = Slider("Button opacity", GameSettings.ButtonOpacity, 0.2f, 0.9f);

            x = area.x + w + 80; y = area.y;
            GameSettings.MusicVolume = Slider("Radio volume", GameSettings.MusicVolume, 0f, 1f);
            GameSettings.SfxVolume = Slider("Sound effects", GameSettings.SfxVolume, 0f, 1f);
            GUI.Label(new Rect(x, y, w, 40), "Graphics", label);
            for (int i = 0; i < 3; i++)
            {
                var preset = (GraphicsPreset)i;
                bool cur = GameSettings.Graphics == preset;
                if (GUI.Button(new Rect(x + i * 205, y + 46, 195, 70), cur ? $"[{preset}]" : preset.ToString(), button))
                {
                    GameSettings.Graphics = preset;
                    GraphicsManager.Apply();
                }
            }
            y += 140;
            if (GUI.Button(new Rect(x, y, w, 80), "Edit button layout", button))
            {
                GameSettings.Save();
                GameManager.Instance.SetPaused(false);
                MobileInput.I.EditMode = true;
            }
            y += 96;
            if (GUI.Button(new Rect(x, y, w, 80), "Reset button layout", button)) { MobileInput.I.ResetLayout(); MobileInput.I.SaveLayout(); }
        }

        void SaveTab(GameManager gm, Rect area)
        {
            bool canSave = WantedSystem.Instance.Stars == 0 && MissionManager.Instance.Active == null && !gm.PlayerInVehicle;
            GUI.Label(new Rect(area.x, area.y, area.width, 40),
                canSave ? "Manual saves store your position, money, unlocks and story progress."
                        : "<color=#ff8080>You can only save on foot, with no wanted level and no mission running.</color>", label);
            for (int slot = 0; slot < SaveSystem.SlotCount; slot++)
            {
                var r = new Rect(area.x, area.y + 60 + slot * 130, area.width, 116);
                GUI.color = new Color(1f, 1f, 1f, 0.06f);
                GUI.DrawTexture(r, UITextures.White);
                GUI.color = Color.white;
                var d = SaveSystem.Peek(slot);
                string name = slot == 0 ? "Autosave" : $"Slot {slot}";
                string info = d == null ? "<color=#888>Empty</color>" : $"{d.savedAt}  ·  {d.missionsSummary}  ·  playing as {CharacterProfile.All[Mathf.Clamp(d.activeIndex, 0, 1)].Name}";
                GUI.Label(new Rect(r.x + 16, r.y + 14, r.width - 500, 90), $"<b>{name}</b>\n<size=22>{info}</size>", label);
                if (slot > 0)
                {
                    GUI.enabled = canSave;
                    if (GUI.Button(new Rect(r.xMax - 470, r.y + 18, 220, 80), "Save", button))
                    {
                        SaveSystem.Save(slot, gm);
                        GameEvents.ShowToast($"Saved to slot {slot}.", 1.5f);
                    }
                    GUI.enabled = true;
                }
                GUI.enabled = d != null;
                if (GUI.Button(new Rect(r.xMax - 236, r.y + 18, 220, 80), "Load", button))
                {
                    if (SaveSystem.Load(slot, gm)) { Close(); GameEvents.ShowToast("Game loaded.", 1.5f); }
                }
                GUI.enabled = true;
            }
        }
    }
}
