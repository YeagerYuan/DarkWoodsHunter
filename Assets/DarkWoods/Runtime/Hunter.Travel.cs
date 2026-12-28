using System;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using DarkWoods.Opening;
using Difficulty = DarkWoods.CampaignSettings.Difficulty;

namespace DarkWoods
{
    // Only an explicit chapter load can apply a story save. Direct scene play and boss tests
    // always start from their own balance, even if a campaign is saved on this machine.
    internal sealed class ChapterEntry
    {
        const string ModeKey = "DWH.Story.Difficulty";
        const string HealthKey = "DWH.Story.MaxHealth";
        internal const string PortPath = "Assets/DarkWoods/Game/Scenes/" + OpeningMenu.Harbour + ".unity";
        static ChapterEntry pending;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => pending = null;

        internal static Difficulty SavedMode
        {
            get
            {
                int value = PlayerPrefs.GetInt(ModeKey);
                return value >= 1 && value <= (int)Difficulty.剧情模式 ? (Difficulty)value : Difficulty.旧存档;
            }
        }

        internal static bool HasSave()
        {
            if (PlayerPrefs.HasKey(ModeKey) || PlayerPrefs.HasKey(HealthKey) || PlayerPrefs.HasKey(OpeningMenu.Unlock)
                || PlayerPrefs.HasKey("DarkWoods.Babbage.P1.Third") || PlayerPrefs.HasKey("DWH.Archive.1.morpheus"))
                return true;
            var archive = Resources.Load<SonnyChapter>("Sonny");
            return archive && archive.档案 != null && archive.档案.Any(card =>
                card != null && PlayerPrefs.HasKey("DWH.Archive.1." + card.编号));
        }

        readonly string chapter;
        readonly Difficulty? newGame;
        readonly float maximum;
        readonly Hunter.FlightPack flight;
        readonly bool campaign;

        ChapterEntry(string chapter, Difficulty? newGame, Hunter boarding)
        {
            this.chapter = chapter;
            this.newGame = newGame;
            campaign = !boarding || boarding.InCampaign;
            maximum = newGame.HasValue ? CampaignSettings.Health(newGame.Value)
                : PlayerPrefs.GetFloat(HealthKey, 0);
            if (boarding) flight = new Hunter.FlightPack(boarding);
        }

        internal static bool Load(string chapter, Difficulty? newGame = null, Hunter boarding = null)
        {
            if (pending != null || PortLoadingScreen.Active) return false;
            if (boarding && (!boarding.Prologue || !float.IsFinite(boarding.health)
                || boarding.health <= 0 || boarding.Reconstructing)) return false;
            pending = new ChapterEntry(chapter, newGame, boarding);
            try
            {
                if (chapter == OpeningMenu.Harbour) PortLoadingScreen.Begin();
                else SceneManager.LoadScene(chapter);
                return true;
            }
            catch (Exception error)
            {
                pending = null;
                Debug.LogException(error);
                return false;
            }
        }

        internal static void Arrive(Hunter h)
        {
            var entry = pending;
            if (entry == null || h.arena.gameObject.scene.name != entry.chapter) return;
            pending = null;
            h.InCampaign = entry.campaign;
            if (entry.chapter == OpeningMenu.Harbour) PortDistrict.FromTutorial = true;
            if (entry.flight != null)
            {
                entry.flight.Unpack(h);
                PlayerPrefs.SetInt(OpeningMenu.Unlock, 1);
            }
            else if (entry.maximum >= 1 && float.IsFinite(entry.maximum))
                h.balance.生命上限 = h.health = entry.maximum;

            // Commit only after successful scene activation. Cancelling the menu never overwrites a save.
            if (entry.newGame.HasValue || (entry.campaign && (entry.maximum < 1 || !float.IsFinite(entry.maximum))))
            {
                PlayerPrefs.SetInt(ModeKey, (int)(entry.newGame ?? SavedMode));
                PlayerPrefs.SetFloat(HealthKey, h.balance.生命上限);
            }
            PlayerPrefs.Save();
        }
    }

    public partial class Hunter
    {
        internal bool InCampaign { get; set; }

        // Preserve the exact grid, the selected gun in each colour and even empty magazines.
        // No pickup logic, starter ammo or equipment grants run against the arriving pack.
        internal sealed class FlightPack
        {
            readonly FieldPack inventory;
            readonly Stack[] excess;
            readonly int heldSlot, previousGun;
            readonly float life, maximum, energy;

            internal FlightPack(Hunter h)
            {
                h.SyncGuns();
                for (int i = 0; i < 2; ++i) h.SaveRounds(i);
                inventory = new FieldPack(h.balance, true);
                inventory.items.Clear();
                foreach (var s in h.pack.items)
                    inventory.items.Add(new Stack
                    {
                        kind = s.kind, count = s.count, cell = s.cell, vertical = s.vertical, rounds = s.rounds
                    });
                for (int i = 0; i < 3; ++i)
                    if (h.pack.Equipped(i) is Stack gun) inventory.ChooseCell(i, gun.cell);
                excess = h.pendingSupplies.Select(CopySupply).ToArray();
                heldSlot = h.slot;
                previousGun = h.lastGun;
                maximum = Mathf.Max(1, h.balance.生命上限);
                life = Mathf.Clamp(h.health, 1, maximum);
                energy = h.stamina;
            }

            internal void Unpack(Hunter h)
            {
                h.balance.生命上限 = maximum;
                h.health = life;
                h.stamina = Mathf.Clamp(energy, 0, h.balance.体力上限);
                h.pack = inventory;
                h.pendingSupplies.AddRange(excess);
                h.slot = inventory.Equipped(heldSlot) != null ? heldSlot :
                    inventory.Equipped(2) != null ? 2 : inventory.Equipped(0) != null ? 0 : 1;
                h.lastGun = h.slot < 2 ? h.slot : previousGun;
            }
        }
    }
}
