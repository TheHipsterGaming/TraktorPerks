using TraktorPerks;

internal static class MenuChecks
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool good, string description) { if (!good) throw new Exception(description); checks++; }
        var earned = PerkState.Create("111111111111111111111111");
        earned.Unlocks[0] = true; earned.Unlocks[2] = true;
        var draft = PerkState.Create(earned.Profile);
        draft.Points[(int)Perk.Damage] = 7;
        Check(LoadoutEditor.Assign(draft, earned, (int)Perk.Damage, 0) == "", "Catalog drop into empty slot");
        Check(LoadoutEditor.Assign(draft, earned, (int)Perk.Stamina, 1) == "", "Second catalog drop");
        Check(LoadoutEditor.Assign(draft, earned, (int)Perk.Damage, 1) == "", "Moving occupied perk swaps destination");
        Check(draft.Slots[0] == (int)Perk.Stamina && draft.Slots[1] == (int)Perk.Damage, "Swap preserves both equipped perks");
        Check(Rules.Validate(draft, earned, 20) == "", "Drag result is a server-valid loadout");
        var before = (int[])draft.Slots.Clone();
        Check(LoadoutEditor.Assign(draft, earned, (int)Perk.Recoil, 4) != "" && before.SequenceEqual(draft.Slots), "Drop onto locked hex changes nothing");
        Check(LoadoutEditor.Assign(draft, earned, (int)Perk.Mtf, 0) != "" && before.SequenceEqual(draft.Slots), "Locked unique perk cannot be dragged into loadout");
        Check(LoadoutEditor.Assign(draft, earned, (int)Perk.Recoil, 0) == "" && draft.Slots[0] == (int)Perk.Recoil, "New catalog perk replaces target without duplicating");
        Check(LoadoutEditor.Assign(draft, earned, (int)Perk.Damage, 2) == "" && draft.Slots[1] == -1, "Catalog drag of already equipped perk moves it");
        Check(LoadoutEditor.Remove(draft, 2) && draft.Points[(int)Perk.Damage] == 7, "Unequipping preserves allocated points");
        Check(!LoadoutEditor.Remove(draft, -1) && !LoadoutEditor.Remove(draft, 99), "Invalid unequip cannot mutate state");
        for (int i = 0; i < Rules.SlotLimit; i++)
        {
            float x = PerkMenuGeometry.SlotX(i), y = PerkMenuGeometry.SlotY(i), r = PerkMenuGeometry.HexRadius;
            Check(PerkMenuGeometry.ContainsHex(x, y, x, y, r), "Hex center is a drop target");
            Check(!PerkMenuGeometry.ContainsHex(x + r * .9f, y + r * .9f, x, y, r), "Transparent rectangular hex corner is not a drop target");
            Check(x-r > 24 && x+r < 670 && y-r > 172 && y+r < 576, "Every ring slot stays inside its panel");
            for (int other = i + 1; other < Rules.SlotLimit; other++)
            {
                double dx = x - PerkMenuGeometry.SlotX(other), dy = y - PerkMenuGeometry.SlotY(other);
                Check(Math.Sqrt(dx*dx+dy*dy) > 2*r, "Slot hit targets never overlap");
            }
        }
        return checks;
    }
}
