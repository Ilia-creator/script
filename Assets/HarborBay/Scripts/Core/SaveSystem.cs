using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HarborBay
{
    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public string savedAt;
        public int money;
        public int activeIndex;
        public Vector3 pos0, pos1;
        public float yaw0, yaw1;
        public string weapon0, weapon1;
        public List<string> completed = new List<string>();
        public List<string> weapons = new List<string>();
        public List<string> outfitsOwned = new List<string>();
        public int[] outfits = new int[2];
        public int engine;
        public bool safehouse;
        public float armor0, armor1;
        public float timeOfDay;
        public List<int> tokens = new List<int>();
        public string missionsSummary;
    }

    /// <summary>JSON save slots in persistentDataPath. Slot 0 is the autosave; 1–3 are manual.</summary>
    public static class SaveSystem
    {
        public const int SlotCount = 4;

        static string PathFor(int slot) => Path.Combine(Application.persistentDataPath, $"harborbay_slot{slot}.json");

        public static bool Exists(int slot) => File.Exists(PathFor(slot));

        public static SaveData Peek(int slot)
        {
            try { return Exists(slot) ? JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFor(slot))) : null; }
            catch (Exception e) { Debug.LogWarning("Save read failed: " + e.Message); return null; }
        }

        public static void Save(int slot, GameManager gm)
        {
            var p0 = gm.Protagonists[0];
            var p1 = gm.Protagonists[1];
            var d = new SaveData
            {
                savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                money = gm.Money,
                activeIndex = gm.ActiveIndex,
                pos0 = p0.transform.position, yaw0 = p0.transform.eulerAngles.y,
                pos1 = p1.transform.position, yaw1 = p1.transform.eulerAngles.y,
                weapon0 = p0.Weapon.Current.Name, weapon1 = p1.Weapon.Current.Name,
                completed = new List<string>(MissionManager.Instance.Completed),
                weapons = new List<string>(gm.OwnedWeapons),
                outfitsOwned = new List<string>(gm.OwnedOutfits),
                outfits = (int[])gm.Outfits.Clone(),
                engine = gm.EngineUpgrade,
                safehouse = gm.HasSafehouse,
                armor0 = p0.Health.Armor, armor1 = p1.Health.Armor,
                timeOfDay = gm.Environment.TimeOfDay,
                tokens = new List<int>(Collectibles.Instance.Collected),
            };
            d.missionsSummary = $"{d.completed.Count}/10 missions · {Util.Money(d.money)}";
            try { File.WriteAllText(PathFor(slot), JsonUtility.ToJson(d)); }
            catch (Exception e) { Debug.LogWarning("Save failed: " + e.Message); GameEvents.ShowToast("Save failed.", 2f); }
        }

        public static bool Load(int slot, GameManager gm)
        {
            var d = Peek(slot);
            if (d == null) return false;

            MissionManager.Instance.AbortSilently();
            WantedSystem.Instance.Clear();
            foreach (var p in gm.Protagonists) p.ForceLeaveVehicle();

            gm.Money = d.money;
            gm.OwnedWeapons.Clear();
            gm.OwnedWeapons.AddRange(d.weapons.Count > 0 ? d.weapons : new List<string> { "Fists", "Pistol" });
            gm.OwnedOutfits.Clear();
            foreach (var o in d.outfitsOwned) gm.OwnedOutfits.Add(o);
            gm.OwnedOutfits.Add("0-0"); gm.OwnedOutfits.Add("1-0");
            for (int i = 0; i < 2; i++)
            {
                gm.Outfits[i] = d.outfits != null && d.outfits.Length > i ? d.outfits[i] : 0;
                gm.Protagonists[i].SetOutfit(gm.Outfits[i]);
            }
            gm.EngineUpgrade = d.engine;
            gm.HasSafehouse = d.safehouse;
            gm.Environment.TimeOfDay = d.timeOfDay;

            gm.Protagonists[0].Teleport(d.pos0, d.yaw0);
            gm.Protagonists[1].Teleport(d.pos1, d.yaw1);
            gm.Protagonists[0].Health.ResetHealth();
            gm.Protagonists[1].Health.ResetHealth();
            gm.Protagonists[0].Health.Armor = d.armor0;
            gm.Protagonists[1].Health.Armor = d.armor1;
            gm.Protagonists[0].Weapon.Equip(string.IsNullOrEmpty(d.weapon0) ? "Pistol" : d.weapon0);
            gm.Protagonists[1].Weapon.Equip(string.IsNullOrEmpty(d.weapon1) ? "Pistol" : d.weapon1);
            if (gm.ActiveIndex != d.activeIndex) gm.SwitchTo(d.activeIndex);
            gm.Cam.SetTarget(gm.Player.transform, true);

            MissionManager.Instance.Completed.Clear();
            foreach (var m in d.completed) MissionManager.Instance.Completed.Add(m);
            MissionManager.Instance.RefreshMarkers();

            Collectibles.Instance.Collected.Clear();
            foreach (var t in d.tokens) Collectibles.Instance.Collected.Add(t);
            Collectibles.Instance.ApplyCollected();
            return true;
        }
    }
}
