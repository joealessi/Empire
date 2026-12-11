public class CombatResult
{
    public Unit Attacker { get; set; }
    public Unit Defender { get; set; }
    public TilePosition AttackerOriginalPosition { get; set; }
    public List<CombatRound> Rounds { get; set; }
    public bool AttackerWon { get; set; }
    public bool DefenderWon { get; set; }
    public bool AttackerEscaped { get; set; }
    
    public int AttackerInitialLife { get; set; }
    public int DefenderInitialLife { get; set; }

    // Veteran status as it stood before this fight was resolved
    public bool AttackerWasVeteran { get; set; }
    public bool DefenderWasVeteran { get; set; }

    // Experience and rank before the fight, so a fight the player breaks off part-way
    // (which nobody won) can take back what its precomputed ending awarded.
    public int AttackerExperienceBefore { get; set; }
    public int DefenderExperienceBefore { get; set; }
    public bool AttackerWasElite { get; set; }
    public bool DefenderWasElite { get; set; }

    // Names before the fight: a computer power's unit is named the moment it is promoted (Game.CalculateCombat),
    // so the combat window shows these rather than give the ending away, and a broken-off fight puts them back.
    public string? AttackerDesignationBefore { get; set; }
    public string? DefenderDesignationBefore { get; set; }

    /// <summary>Puts both units' experience, rank and name back as they were before this fight.</summary>
    public void UndoPromotions()
    {
        Undo(Attacker, AttackerExperienceBefore, AttackerWasVeteran, AttackerWasElite, AttackerDesignationBefore);
        Undo(Defender, DefenderExperienceBefore, DefenderWasVeteran, DefenderWasElite, DefenderDesignationBefore);
    }

    private static void Undo(Unit unit, int experience, bool wasVeteran, bool wasElite, string? designation)
    {
        if (unit == null) return;
        unit.Designation = designation;
        if (unit.IsElite && !wasElite)
        {
            unit.Attack--;      // the +1 Power and +1 Toughness that came with the promotion
            unit.Defense--;
        }
        unit.IsElite = wasElite;
        unit.IsVeteran = wasVeteran;
        unit.Experience = experience;
    }

    // What the Enterprise News Network was told about this fight, if a unit was lost in
    // it. A fight the player breaks off did not end that way: mark it Retracted.
    public NewsEvent News { get; set; }

    public Structure DefendingStructure { get; set; }
    public bool StructureDestroyed { get; set; }

    // Life removed from DefendingStructure by this attack (0 = the attack missed)
    public int DamageDealt { get; set; }

    public CombatResult()
    {
        Rounds = new List<CombatRound>();
    }
}

/// <summary>
/// A unit promoted in a fight (Game.Promotions): the rank it reached ("Veteran" or "Elite") and the battle report
/// that tells of it, which the window updates with the name the player gives.
/// </summary>
public record UnitPromotion(Unit Unit, string Rank, NewsEvent? News);