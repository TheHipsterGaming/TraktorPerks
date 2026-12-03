using System;
using System.Linq;
using UnityEngine;
using U = TraktorPerks.Client.MenuArt;

namespace TraktorPerks.Client
{
    public sealed partial class Plugin
    {
        private MenuArt art;
        private Vector2 pointer, scroll, dragOrigin;
        private int selectedSlot, selectedPerk, dragCandidate = -1, draggedPerk = -1, dragSource = -1, dragControl;
        private bool uniqueTab, scrolling;
        private float scrollGrab;
        private string search = "", tooltip = "";
        private GameObject menuInputBlocker;
        private readonly Rect catalog = new Rect(700, 278, 598, 452);
        private bool CanEdit => !InRaid && !busy && !needsRelog && !confirmRelog && draft != null && view != null;

        private void BlockUnderlyingMenu()
        {
            if (menuInputBlocker != null) return;
            menuInputBlocker = new GameObject("TraktorPerks.MenuInputBlocker", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.GraphicRaycaster));
            menuInputBlocker.hideFlags = HideFlags.HideAndDontSave;
            DontDestroyOnLoad(menuInputBlocker);
            var canvas = menuInputBlocker.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            var hitSurface = new GameObject("PointerShield", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            hitSurface.transform.SetParent(menuInputBlocker.transform, false);
            var rect = hitSurface.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var image = hitSurface.GetComponent<UnityEngine.UI.Image>();
            image.color = Color.clear;
            image.raycastTarget = true;
        }

        private void ReleaseUnderlyingMenu()
        {
            if (menuInputBlocker == null) return;
            menuInputBlocker.SetActive(false);
            Destroy(menuInputBlocker);
            menuInputBlocker = null;
        }

        private void OnGUI()
        {
            if (raidOpen) { DrawRaidSummary(); return; }
            if (!open || InRaid || headless) return;
            if (art == null) art = new MenuArt();
            var evt = Event.current;
            float scale = Mathf.Min((Screen.width - 32f) / PerkMenuGeometry.Width, (Screen.height - 32f) / PerkMenuGeometry.Height);
            Vector2 origin = new Vector2((Screen.width - PerkMenuGeometry.Width * scale) / 2, (Screen.height - PerkMenuGeometry.Height * scale) / 2);
            pointer = (evt.mousePosition - origin) / scale;
            Matrix4x4 oldMatrix = GUI.matrix;
            Color oldColor = GUI.color;
            int oldDepth = GUI.depth;
            bool oldEnabled = GUI.enabled;
            try
            {
                GUI.depth = -900;
                U.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .84f));
                GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(scale, scale, 1));
                GUI.color = Color.white;
                dragControl = GUIUtility.GetControlID(GetInstanceID() ^ 0x7731, FocusType.Passive);
                HandleDrag(evt);
                tooltip = "";
                U.Fill(new Rect(0, 0, 1340, 860), U.Ink);
                GUI.DrawTextureWithTexCoords(new Rect(0, 0, 1340, 860), art.Grain, new Rect(0, 0, 12, 8));
                U.Frame(new Rect(0, 0, 1340, 860), U.Line);
                GUI.enabled = oldEnabled && !needsRelog && !confirmRelog;
                DrawHeader();
                if (view == null || draft == null)
                {
                    art.Text(new Rect(50, 220, 1240, 70), "ESTABLISHING PROFILE LINK", 24, U.Ivory, true, TextAnchor.MiddleCenter);
                    art.Text(new Rect(200, 300, 940, 90), message, 16, U.Muted, false, TextAnchor.MiddleCenter);
                    if (Button(new Rect(540, 420, 260, 42), "RETRY CONNECTION", !busy)) _ = Fetch(false);
                }
                else
                {
                    DrawRing(); DrawDetails(); DrawCatalog(evt); DrawFooter();
                }
                GUI.enabled = oldEnabled;
                if (needsRelog || confirmRelog) DrawModal();
                else if (draggedPerk >= 0) DrawGhost();
                else if (tooltip.Length > 0) DrawTooltip();
                // The overlay owns pointer input while open. Keyboard focus remains with its search field.
                if (evt.type == EventType.MouseDown || evt.type == EventType.MouseUp || evt.type == EventType.ScrollWheel) evt.Use();
            }
            finally { GUI.matrix = oldMatrix; GUI.color = oldColor; GUI.depth = oldDepth; GUI.enabled = oldEnabled; }
        }

        private bool Button(Rect rect, string label, bool enabled = true, bool primary = false)
        {
            bool active = enabled && GUI.enabled && draggedPerk < 0 && dragCandidate < 0;
            bool hover = rect.Contains(pointer) && active;
            U.Fill(rect, primary ? (hover ? U.Bright : U.Gold) : hover ? new Color(.19f, .20f, .16f) : U.Panel);
            U.Frame(rect, primary ? U.Gold : hover ? U.Gold : U.Line);
            art.Text(rect, label, 13, !active ? U.Muted : primary ? U.Ink : U.Ivory, true, TextAnchor.MiddleCenter);
            bool before = GUI.enabled; GUI.enabled = active;
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.enabled = before;
            return clicked;
        }

        private void DrawHeader()
        {
            U.Fill(new Rect(0, 0, 5, 96), U.Gold);
            art.Text(new Rect(27, 18, 650, 16), "TRAKTOR  /  PMC DEVELOPMENT", 12, U.Gold, true);
            art.Text(new Rect(24, 39, 700, 43), "PERK LOADOUT", 34, U.Ivory, true);
            art.Text(new Rect(27, 83, 700, 16), "ADAPT.  SURVIVE.  ADVANCE.", 11, U.Muted);
            art.Text(new Rect(874, 30, 125, 18), "PMC LEVEL", 11, U.Muted);
            art.Text(new Rect(874, 51, 125, 36), view?.Level.ToString("00") ?? "--", 29, U.Ivory, true);
            art.Text(new Rect(1032, 30, 145, 18), "PRESTIGE", 11, U.Muted);
            art.Text(new Rect(1032, 51, 145, 36), view?.Prestige.ToString("00") ?? "--", 29, U.Ivory, true);
            if (Button(new Rect(1266, 24, 46, 46), "X")) Close();
            U.Fill(new Rect(24, 115, 1292, 1), U.Line);
            art.Text(new Rect(27, 130, 430, 20), "PERSONAL DOCTRINE  /  " + (view == null ? "CONNECTING" : view.SlotCount + " OF 7 SLOTS AVAILABLE"), 12, U.Muted, true);
            if (view != null && draft != null)
                art.Text(new Rect(760, 125, 552, 27), "POINTS " + Rules.Spent(draft, view.Settings) + " / " + view.Budget + "     QUEST BONUS +" + Rules.Bonus(view.State), 15, U.Ivory, false, TextAnchor.MiddleRight);
        }

        private int SlotAt(Vector2 p)
        {
            for (int i = 0; i < Rules.SlotLimit; i++)
                if (PerkMenuGeometry.ContainsHex(p.x, p.y, PerkMenuGeometry.SlotX(i), PerkMenuGeometry.SlotY(i), PerkMenuGeometry.HexRadius * .96f)) return i;
            return -1;
        }
        private string LockedMilestone(int slot)
        {
            string required = view.Support.MissingSlotMod(slot);
            if (required.Length > 0) return "Install " + required + " mod";
            var missing = Rules.UnlockNames.Where((_, i) => !view.State.Unlocks[i] && view.Support.MilestoneAvailable(i)).ToArray();
            int index = Math.Max(0, slot - view.SlotCount);
            return index < missing.Length ? missing[index] : "Complete another slot milestone";
        }

        private void DrawRing()
        {
            U.Fill(new Rect(24, 172, 646, 404), U.Panel);
            U.Frame(new Rect(24, 172, 646, 404), U.Line);
            art.Text(new Rect(42, 187, 200, 18), "EQUIPPED PERKS", 12, U.Muted, true);
            art.Text(new Rect(468, 187, 182, 18), "01 // 07", 11, U.Muted, false, TextAnchor.UpperRight);
            var center = new Vector2(PerkMenuGeometry.CenterX, PerkMenuGeometry.CenterY);
            for (int i = 0; i < Rules.SlotLimit; i++)
            {
                var p = new Vector2(PerkMenuGeometry.SlotX(i), PerkMenuGeometry.SlotY(i));
                var next = new Vector2(PerkMenuGeometry.SlotX((i + 1) % Rules.SlotLimit), PerkMenuGeometry.SlotY((i + 1) % Rules.SlotLimit));
                U.Segment(center + (p - center).normalized * 68, p, new Color(.20f, .21f, .17f));
                U.Segment(p, next, new Color(.19f, .20f, .16f));
            }
            art.Hex(center.x, center.y, 63, U.Ink, U.Line);
            art.Text(new Rect(center.x - 75, center.y - 36, 150, 58), (view.Budget - Rules.Spent(draft, view.Settings)).ToString("00"), 43, U.Bright, true, TextAnchor.MiddleCenter);
            art.Text(new Rect(center.x - 85, center.y + 21, 170, 35), "AVAILABLE\nPERK POINTS", 10, U.Muted, true, TextAnchor.MiddleCenter);
            int hovered = SlotAt(pointer);
            for (int i = 0; i < Rules.SlotLimit; i++)
            {
                float x = PerkMenuGeometry.SlotX(i), y = PerkMenuGeometry.SlotY(i);
                bool locked = i >= view.SlotCount, hover = hovered == i;
                string required = view.Support.MissingSlotMod(i);
                int perk = locked ? -1 : draft.Slots[i];
                Color edge = locked ? U.Line : perk >= Rules.GenericCount ? U.Gold : U.Ivory;
                if (i == selectedSlot) edge = U.Bright;
                if (draggedPerk >= 0 && hover) edge = locked ? U.Red : U.Bright;
                art.Hex(x, y, PerkMenuGeometry.HexRadius + (hover && !locked ? 2 : 0), locked ? new Color(.065f, .07f, .06f) : U.Ink, edge);
                if (required.Length > 0)
                {
                    U.Segment(new Vector2(x-12,y-12),new Vector2(x+12,y+12),U.Red);
                    U.Segment(new Vector2(x-12,y+12),new Vector2(x+12,y-12),U.Red);
                }
                else if (locked) U.Texture(new Rect(x - 24, y - 25, 48, 48), art.Lock, U.Muted);
                else if (perk >= 0) art.Icon(perk, x, y, 65, perk >= Rules.GenericCount ? U.Gold : U.Ivory);
                else
                {
                    U.Fill(new Rect(x - 10, y, 20, 1), U.Muted); U.Fill(new Rect(x, y - 10, 1, 20), U.Muted);
                }
                art.Text(new Rect(x - 58, y + 49, 116, 22), required.Length > 0 ? "INSTALL " + required.ToUpperInvariant() : (i + 1).ToString("00") + (locked ? " / LOCKED" : " / SLOT"), 10, locked ? U.Muted : U.Ivory, false, TextAnchor.UpperCenter);
                if (!hover) continue;
                tooltip = locked ? "SLOT LOCKED\nEarn another slot by completing a milestone.\n" + LockedMilestone(i) : perk >= 0 ? Rules.Catalog[perk].Name + "\nDrag to move or swap. Right-click to unequip." : "EMPTY SLOT\nDrop an unlocked perk here.";
                var evt = Event.current;
                if (evt.type == EventType.MouseDown && GUI.enabled)
                {
                    selectedSlot = i;
                    if (locked) selectedPerk = -1;
                    else if (perk >= 0)
                    {
                        selectedPerk = perk;
                        if (evt.button == 1 && CanEdit) RemoveSlot(i);
                        else if (evt.button == 0 && CanEdit) BeginPerkDrag(perk, i);
                    }
                    evt.Use();
                }
            }
        }

        private void DrawDetails()
        {
            var panel = new Rect(24, 586, 646, 164);
            U.Fill(panel, U.Panel); U.Frame(panel, U.Line);
            if (selectedPerk < 0)
            {
                U.Texture(new Rect(44, 618, 60, 60), art.Lock, U.Muted);
                string required = view.Support.MissingSlotMod(selectedSlot);
                art.Text(new Rect(126, 606, 520, 25), "SLOT " + (selectedSlot + 1).ToString("00") + (required.Length > 0 ? " / MOD REQUIRED" : " / LOCKED"), 20, U.Ivory, true);
                art.Text(new Rect(126, 640, 510, 75), required.Length > 0 ? "Install " + required + " mod to enable this slot's quest milestone." : "Complete an outstanding milestone to earn another slot.\n" + LockedMilestone(selectedSlot), 14, U.Muted);
                return;
            }
            int id = selectedPerk;
            var def = Rules.Catalog[id];
            bool unlocked = Rules.CanEquip(view.State, id,view.Support), generic = id < Rules.GenericCount;
            art.Hex(78, 643, 43, U.Ink, unlocked ? U.Gold : U.Line);
            art.Icon(id, 78, 643, 59, unlocked ? U.Ivory : U.Muted);
            art.Text(new Rect(135, 600, 510, 25), def.Name.ToUpperInvariant(), 19, U.Ivory, true);
            art.Text(new Rect(135, 631, 505, 48), UniqueBonuses.Description(id, view.Settings), 13, U.Muted);
            if (!unlocked)
            {
                art.Text(new Rect(135, 687, 505, 47), "REQUIRES: " + def.Quest + "\nQUEST REWARD: +" + def.Reward + " GENERIC POINTS", 12, U.Gold);
                return;
            }
            if (generic)
            {
                int percent = draft.Points[id] + 1;
                int maximum = Rules.Maximum(id, view.Settings);
                int cost = Rules.Cost(id, view.Settings);
                U.Fill(new Rect(135, 691, 219, 4), U.Line);
                U.Fill(new Rect(135, 691, 219f * percent / maximum, 4), U.Gold);
                art.Text(new Rect(135, 704, 220, 25), percent + "% / " + maximum + "%   " + cost + " PT / 1%", 12, U.Ivory);
                int available = (int)Math.Min(maximum - percent, (view.Budget - Rules.Spent(draft, view.Settings)) / cost);
                if (Button(new Rect(367, 688, 39, 36), "-", CanEdit && draft.Points[id] > 0)) { draft.Points[id]--; dirty = true; }
                if (Button(new Rect(412, 688, 39, 36), "+", CanEdit && available > 0)) { draft.Points[id]++; dirty = true; }
                if (Button(new Rect(457, 688, 47, 36), "+10", CanEdit && available > 0)) { draft.Points[id] += Math.Min(10, available); dirty = true; }
            }
            else art.Text(new Rect(135, 692, 360, 43), "QUEST PERK  /  NO POINT COST\n+" + def.Reward + " POINT REWARD EARNED", 12, U.Gold);
            int equipped = Array.IndexOf(draft.Slots, id);
            if (Button(new Rect(517, 688, 131, 36), equipped >= 0 ? "UNEQUIP" : "EQUIP / " + (selectedSlot + 1).ToString("00"), CanEdit && (equipped >= 0 || selectedSlot < view.SlotCount)))
            {
                if (equipped >= 0) RemoveSlot(equipped); else Equip(id, selectedSlot);
            }
        }

        private void DrawCatalog(Event evt)
        {
            U.Fill(new Rect(688, 172, 628, 578), U.Panel); U.Frame(new Rect(688, 172, 628, 578), U.Line);
            if (Button(new Rect(700, 184, 284, 35), "GENERIC / 14", true, !uniqueTab)) { uniqueTab = false; scroll.y = 0; }
            int questCount = Enumerable.Range(Rules.GenericCount,Rules.Catalog.Length-Rules.GenericCount).Count(view.Support.PerkAvailable);
            if (Button(new Rect(992, 184, 312, 35), "QUEST PERKS / " + questCount, true, uniqueTab)) { uniqueTab = true; scroll.y = 0; }
            U.Fill(new Rect(700, 232, 604, 34), U.Ink); U.Frame(new Rect(700, 232, 604, 34), U.Line);
            if (search.Length == 0 && GUIUtility.keyboardControl == 0) art.Text(new Rect(714, 241, 400, 20), "SEARCH PERKS", 12, U.Muted);
            string nextSearch = GUI.TextField(new Rect(700, 232, 604, 34), search, 80, art.Search);
            if (search != nextSearch) { search = nextSearch; scroll.y = 0; }
            int[] visible = Enumerable.Range(uniqueTab ? Rules.GenericCount : 0, uniqueTab ? Rules.Catalog.Length - Rules.GenericCount : Rules.GenericCount)
                .Where(i => view.Support.PerkAvailable(i) && (search.Length == 0 || Rules.Catalog[i].Name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || Rules.Catalog[i].Quest.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0)).ToArray();
            float extent = Math.Max(0, visible.Length * 86 - catalog.height);
            if (evt.type == EventType.ScrollWheel && catalog.Contains(pointer)) { scroll.y = Mathf.Clamp(scroll.y + evt.delta.y * 28, 0, extent); evt.Use(); }
            scroll.y = Mathf.Clamp(scroll.y, 0, extent);
            GUI.BeginGroup(catalog);
            try
            {
                for (int row = 0; row < visible.Length; row++)
                {
                    float y = row * 86 - scroll.y;
                    if (y + 80 < 0 || y > catalog.height) continue;
                    int id = visible[row], equipped = Array.IndexOf(draft.Slots, id);
                    var def = Rules.Catalog[id];
                    bool unlocked = Rules.CanEquip(view.State, id,view.Support);
                    var local = new Rect(0, y, catalog.width - 12, 80);
                    var screen = new Rect(catalog.x, catalog.y + y, local.width, 80);
                    bool hover = catalog.Contains(pointer) && screen.Contains(pointer);
                    U.Fill(local, selectedPerk == id ? new Color(.16f, .17f, .14f) : hover ? new Color(.125f, .135f, .11f) : U.Ink);
                    U.Frame(local, selectedPerk == id ? U.Gold : new Color(.16f, .18f, .14f));
                    if (equipped >= 0) U.Fill(new Rect(0, y, 3, 80), U.Gold);
                    art.Hex(42, y + 40, 33, U.Panel, unlocked ? uniqueTab ? U.Gold : U.Line : U.Line);
                    art.Icon(id, 42, y + 40, 47, unlocked ? uniqueTab ? U.Gold : U.Ivory : U.Muted);
                    art.Text(new Rect(86, y + 12, 377, 25), def.Name.ToUpperInvariant(), 15, unlocked ? U.Ivory : U.Muted, true);
                    art.Text(new Rect(86, y + 44, 466, 26), uniqueTab ? def.Quest : "CAP " + Rules.Maximum(id, view.Settings) + "%    /    " + Rules.Cost(id, view.Settings) + " PT PER 1%    /    " + (draft.Points[id] + 1) + "% ALLOCATED", 11, unlocked ? U.Muted : U.Gold);
                    if (!unlocked) U.Texture(new Rect(542, y + 13, 23, 23), art.Lock, U.Muted);
                    else art.Text(new Rect(463, y + 13, 102, 20), equipped >= 0 ? "SLOT " + (equipped + 1).ToString("00") : "DRAG TO SLOT", 10, equipped >= 0 ? U.Gold : U.Muted, false, TextAnchor.UpperRight);
                    if (hover && evt.type == EventType.MouseDown && evt.button == 0 && GUI.enabled)
                    {
                        selectedPerk = id;
                        if (unlocked && CanEdit) BeginPerkDrag(id, -1);
                        evt.Use();
                    }
                }
                if (visible.Length == 0) art.Text(new Rect(10, 60, 560, 60), "NO MATCHING PERKS", 16, U.Muted, false, TextAnchor.MiddleCenter);
            }
            finally { GUI.EndGroup(); }
            if (extent > 0)
            {
                float thumbHeight = Mathf.Max(36, catalog.height * catalog.height / (visible.Length * 86));
                var thumb = new Rect(1299, catalog.y + (catalog.height - thumbHeight) * scroll.y / extent, 5, thumbHeight);
                U.Fill(new Rect(1300, catalog.y, 3, catalog.height), U.Line);
                U.Fill(thumb, scrolling || thumb.Contains(pointer) ? U.Gold : U.Muted);
                if (CanEdit && evt.type == EventType.MouseDown && evt.button == 0 && thumb.Contains(pointer))
                { scrolling = true; scrollGrab = pointer.y - thumb.y; GUIUtility.hotControl = dragControl; evt.Use(); }
                if (scrolling && evt.type == EventType.MouseDrag)
                { scroll.y = Mathf.Clamp((pointer.y - catalog.y - scrollGrab) / (catalog.height - thumbHeight) * extent, 0, extent); evt.Use(); }
                if (scrolling && evt.type == EventType.MouseUp) { CancelMenuDrag(); evt.Use(); }
            }
            art.Text(new Rect(708, 732, 592, 14), draggedPerk >= 0 && dragSource >= 0 ? "DROP IN THIS PANEL TO UNEQUIP" : "DRAG A PERK INTO AN UNLOCKED HEXAGON", 10, draggedPerk >= 0 ? U.Bright : U.Muted, true, TextAnchor.MiddleCenter);
        }

        private void DrawFooter()
        {
            string status = busy ? "SYNCHRONIZING PROFILE..." : message;
            if (view.MissingQuests.Length > 0) status = "MISSING QUEST DEFINITIONS: " + view.MissingQuests.Length + " / " + view.MissingQuests[0];
            art.Text(new Rect(27, 759, 1285, 25), status, 12, U.Muted);
            U.Fill(new Rect(24, 788, 1292, 1), U.Line);
            if (Button(new Rect(24, 803, 196, 38), "SAVE LOADOUT", CanEdit && dirty, true))
            {
                CancelMenuDrag();
                if (LoadoutEditor.NeedsPocketReload(draft,view)) confirmRelog = true;
                else _ = Fetch(true);
            }
            if (Button(new Rect(232, 803, 164, 38), "DISCARD / REFRESH", CanEdit))
            { CancelMenuDrag(); dirty = false; draft = Copy(view.State); _ = Fetch(false); }
            if (Button(new Rect(408, 803, 164, 38), "REFUND POINTS", CanEdit))
            { Array.Clear(draft.Points, 0, draft.Points.Length); dirty = true; }
            art.Text(new Rect(607, 800, 700, 43), dirty ? "UNSAVED CHANGES\nSAVE TO APPLY YOUR DOCTRINE" : "LOADOUT SYNCHRONIZED\n" + key.Value.ToString().ToUpperInvariant() + " / CLOSE     RIGHT-CLICK A SLOT / UNEQUIP", 11, dirty ? U.Gold : U.Muted, true, TextAnchor.MiddleRight);
        }

        private void BeginPerkDrag(int perk, int source)
        {
            dragCandidate = perk; dragSource = source; dragOrigin = pointer;
            GUIUtility.keyboardControl = 0; GUIUtility.hotControl = dragControl;
        }
        private void HandleDrag(Event evt)
        {
            if (!CanEdit && dragCandidate >= 0) CancelMenuDrag();
            if (dragCandidate < 0) return;
            if (evt.type == EventType.MouseDrag)
            {
                if (Vector2.Distance(pointer, dragOrigin) >= 5) draggedPerk = dragCandidate;
                evt.Use();
            }
            if (evt.type != EventType.MouseUp) return;
            if (draggedPerk >= 0)
            {
                int target = SlotAt(pointer);
                if (target >= 0) Equip(draggedPerk, target);
                else if (dragSource >= 0 && new Rect(688, 172, 628, 578).Contains(pointer)) RemoveSlot(dragSource);
            }
            CancelMenuDrag(); evt.Use();
        }
        private void Equip(int perk, int slot)
        {
            string error = LoadoutEditor.Assign(draft, view.State, perk, slot,view.Support);
            if (error.Length > 0) { message = error; return; }
            selectedSlot = slot; selectedPerk = perk; dirty = true; message = "Loadout edited. Save to apply.";
        }
        private void RemoveSlot(int slot)
        {
            if (LoadoutEditor.Remove(draft, slot)) { dirty = true; message = "Perk returned to catalog. Allocated points stay reserved until refunded."; }
        }
        private bool CancelMenuDrag()
        {
            bool hadDrag = dragCandidate >= 0 || scrolling;
            dragCandidate = draggedPerk = dragSource = -1; scrolling = false;
            if (dragControl != 0 && GUIUtility.hotControl == dragControl) GUIUtility.hotControl = 0;
            return hadDrag;
        }
        private void DrawGhost()
        {
            float x = Mathf.Clamp(pointer.x, 40, 1300), y = Mathf.Clamp(pointer.y - 10, 40, 810);
            art.Hex(x, y, 39, new Color(.09f, .10f, .08f, .96f), SlotAt(pointer) >= view.SlotCount ? U.Red : U.Bright);
            art.Icon(draggedPerk, x, y, 53, U.Ivory);
            var r = new Rect(Mathf.Clamp(x - 120, 10, 1090), y + 43, 240, 40);
            U.Fill(r, U.Ink); art.Text(r, Rules.Catalog[draggedPerk].Name, 12, U.Ivory, true, TextAnchor.MiddleCenter);
        }
        private void DrawTooltip()
        {
            var r = new Rect(Mathf.Clamp(pointer.x + 20, 10, 974), Mathf.Clamp(pointer.y + 20, 10, 734), 356, 116);
            U.Fill(r, U.Ink); U.Frame(r, U.Gold);
            art.Text(new Rect(r.x + 15, r.y + 12, r.width - 30, r.height - 20), tooltip, 13, U.Ivory);
        }
        private void DrawModal()
        {
            U.Fill(new Rect(0, 0, 1340, 860), new Color(0, 0, 0, .85f));
            var r = new Rect(350, 280, 640, 296);
            U.Fill(r, U.Panel); U.Frame(r, U.Gold);
            art.Text(new Rect(380, 303, 580, 35), needsRelog ? "PROFILE RELOAD REQUIRED" : "POCKET CONFIGURATION CHANGE", 24, U.Ivory, true);
            art.Text(new Rect(380, 355, 580, 122), needsRelog ? message : requestFailed ? "SAVE FAILED\n" + message : "Simp changes your pocket dimensions. Empty every pocket, including special slots.\n\nSave and quit, then relaunch the game to load your new pockets.", 16, requestFailed ? U.Red : U.Muted);
            if (needsRelog)
            { if (Button(new Rect(380, 503, 580, 42), "QUIT GAME TO RELOAD PROFILE", !busy, true)) Application.Quit(); }
            else
            {
                if (Button(new Rect(380, 503, 368, 42), "SAVE AND QUIT", !busy, true)) _ = Fetch(true);
                if (Button(new Rect(764, 503, 196, 42), "BACK", !busy)) confirmRelog = false;
            }
        }
    }
}
