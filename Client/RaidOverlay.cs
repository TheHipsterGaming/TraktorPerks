using System;
using System.Linq;
using EFT;
using UnityEngine;
using U = TraktorPerks.Client.MenuArt;

namespace TraktorPerks.Client
{
    public sealed partial class Plugin
    {
        private bool raidOpen;
        private float nextRaidSummary;
        private RaidSummary raidSummary;
        private bool raidHasWeapon;
        private string raidWeaponGroups = "";

        private void OpenRaidSummary()
        {
            raidOpen = true;
            RefreshRaidSummary();
            _ = Fetch(false);
        }

        private void CloseRaidSummary() { raidOpen = false; raidSummary = null; }

        private void RefreshRaidSummary()
        {
            nextRaidSummary = Time.realtimeSinceStartup + .25f;
            var weapon = (Local?.HandsController as Player.FirearmController)?.Item;
            var context = WeaponGroups.SummaryContext(weapon);
            raidHasWeapon = context.Held;
            raidWeaponGroups = string.Join(" + ", new[] { context.Eastern ? "RUAF" : null, context.Nato ? "UNTAR" : null, context.Lmg ? "LMG" : null }.Where(x => x != null).ToArray());
            if (raidWeaponGroups.Length == 0) raidWeaponGroups = "GENERIC BONUSES ONLY";
            raidSummary = RaidSummary.Build(Enumerable.Range(0, Rules.Catalog.Length).Select(i => Effect((Perk)i)).ToArray(), Settings, context, foodTime, drinkTime);
        }

        // Passive HUD: no buttons, cursor changes, raycast shield or event consumption.
        private void DrawRaidSummary()
        {
            if (!InRaid || headless || Event.current.type != EventType.Repaint || raidSummary == null) return;
            if (art == null) art = new MenuArt();
            float scale = Mathf.Min((Screen.width - 32f) / PerkMenuGeometry.Width, (Screen.height - 32f) / PerkMenuGeometry.Height);
            var origin = new Vector2((Screen.width - PerkMenuGeometry.Width * scale) / 2, (Screen.height - PerkMenuGeometry.Height * scale) / 2);
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            int oldDepth = GUI.depth;
            try
            {
                GUI.depth = -900;
                GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(scale, scale, 1));
                GUI.color = Color.white;
                U.Fill(new Rect(0, 0, 1340, 860), new Color(.035f, .04f, .033f, .95f));
                U.Frame(new Rect(0, 0, 1340, 860), U.Line);
                U.Fill(new Rect(0, 0, 5, 96), U.Gold);
                art.Text(new Rect(27, 18, 900, 20), "TRAKTOR  /  RAID DOCTRINE", 12, U.Gold, true);
                art.Text(new Rect(24, 43, 1100, 48), "ACTIVE PERKS", 34, U.Ivory, true);
                art.Text(new Rect(27, 99, 1200, 25), "READ ONLY  /  SAVED LOADOUT  /  GAMEPLAY CONTINUES", 12, U.Muted);
                U.Fill(new Rect(24, 137, 1292, 1), U.Line);
                DrawRaidPerks();
                DrawRaidBonuses();
                U.Fill(new Rect(24, 796, 1292, 1), U.Line);
                art.Text(new Rect(27, 813, 850, 32), "Loadout changes are available outside raid. " + (requestFailed ? "Server refresh delayed." : ""), 12, U.Muted);
                art.Text(new Rect(920, 808, 392, 34), key.Value.ToString().ToUpperInvariant() + " / CLOSE", 14, U.Gold, true, TextAnchor.MiddleRight);
            }
            finally { GUI.matrix = oldMatrix; GUI.color = oldColor; GUI.depth = oldDepth; }
        }

        private void DrawRaidPerks()
        {
            art.Text(new Rect(28, 155, 610, 30), "EQUIPPED & ACTIVE  /  " + raidSummary.Perks.Length.ToString("00"), 15, U.Gold, true);
            if (raidSummary.Perks.Length == 0)
                art.Text(new Rect(42, 233, 575, 120), view == null || Time.realtimeSinceStartup >= validUntil ?
                    "Waiting for a valid perk profile.\nBonuses are inactive until the connection is restored." : "No perks are active in your saved loadout.", 17, U.Muted);
            for (int i = 0; i < raidSummary.Perks.Length; i++)
            {
                var perk = raidSummary.Perks[i];
                float y = 198 + i * 82;
                U.Fill(new Rect(24, y, 628, 76), U.Panel);
                U.Frame(new Rect(24, y, 628, 76), U.Line);
                art.Hex(63, y + 38, 29, U.Ink, perk.Id >= Rules.GenericCount ? U.Gold : U.Line);
                art.Icon(perk.Id, 63, y + 38, 44, U.Ivory);
                art.Text(new Rect(108, y + 9, 524, 23), perk.Name.ToUpperInvariant(), 15, U.Ivory, true);
                art.Text(new Rect(108, y + 33, 524, 39), perk.Description, 11, U.Muted);
            }
        }

        private void DrawRaidBonuses()
        {
            U.Fill(new Rect(678, 150, 638, 625), U.Panel);
            U.Frame(new Rect(678, 150, 638, 625), U.Line);
            art.Text(new Rect(696, 164, 600, 28), "COMBINED BONUSES", 18, U.Gold, true);
            art.Text(new Rect(696, 198, 600, 45), raidHasWeapon ?
                "Weapon totals follow your held firearm: " + raidWeaponGroups + ". Overlaps add together; reductions cap at 100%." :
                "No firearm held. Weapon-specific totals are omitted. Overlaps add together; reductions cap at 100%.", 11, U.Muted);
            float height = Mathf.Min(35, 510f / Math.Max(1, raidSummary.Bonuses.Length));
            for (int i = 0; i < raidSummary.Bonuses.Length; i++)
            {
                var bonus = raidSummary.Bonuses[i];
                float y = 253 + height * i;
                U.Fill(new Rect(696, y + height - 3, 600, 1), U.Line);
                art.Text(new Rect(700, y, 306, height - 3), bonus.Label, 13, U.Ivory);
                art.Text(new Rect(1006, y, 289, height - 3), bonus.Value, 13, U.Bright, true, TextAnchor.UpperRight);
            }
            if (raidSummary.Bonuses.Length == 0)
                art.Text(new Rect(700, 270, 580, 80), "No bonuses currently apply.", 17, U.Muted);
        }
    }
}
