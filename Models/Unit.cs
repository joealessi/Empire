/// <summary>The main direction of a piece's last step: the one of the two axes it moved further along.</summary>
public enum Heading { Right, Left, Up, Down }

/// <summary>Which way a piece is drawn: <see cref="Left"/> for pictures seen from the side (they are mirrored),
/// <see cref="Heading"/> for pictures seen from above (they are turned).</summary>
public readonly record struct Facing(bool Left, Heading Heading)
{
    public static readonly Facing Default = new Facing(false, Heading.Right);

    /// <summary>
    /// The facing after one step from <paramref name="from"/> to <paramref name="to"/>. A step with any
    /// sideways part sets <see cref="Left"/>; a straight up or down step keeps it, so a side-view piece
    /// does not flip on a vertical move. The heading follows the longer of the two parts, sideways on a tie.
    /// </summary>
    public Facing After(TilePosition from, TilePosition to)
    {
        int dx = to.X - from.X, dy = to.Y - from.Y;
        if (dx == 0 && dy == 0) return this;
        bool left = dx != 0 ? dx < 0 : Left;
        Heading heading = Math.Abs(dx) >= Math.Abs(dy) ? (dx < 0 ? Heading.Left : Heading.Right) : (dy < 0 ? Heading.Up : Heading.Down);
        return new Facing(left, heading);
    }
}

public abstract class Unit
{
    public int UnitId { get; set; }
    public int OwnerId { get; set; }

    private TilePosition position;
    private bool placed;

    /// <summary>
    /// Where the unit is. Every move in the game goes through here, so this is also where the unit turns to
    /// face the way it went (<see cref="FacingLeft"/>, <see cref="Heading"/>). The first placement does not
    /// turn it (nor does loading a save, which places it once), and nor do steps into or out of cargo or
    /// storage, which pass through the off-map position (-1, -1).
    /// </summary>
    public TilePosition Position
    {
        get => position;
        set
        {
            if (placed && position.X >= 0 && position.Y >= 0 && value.X >= 0 && value.Y >= 0)
            {
                Facing turned = CurrentFacing().After(position, value);
                FacingLeft = turned.Left;
                Heading = turned.Heading;
            }
            position = value;
            placed = true;
        }
    }

    /// <summary>True when the unit's last sideways step went left. Saved with the game.</summary>
    public bool FacingLeft { get; set; }

    /// <summary>The main direction of the unit's last step. Saved with the game.</summary>
    public Heading Heading { get; set; } = Heading.Right;

    public Facing CurrentFacing() => new Facing(FacingLeft, Heading);
    public double MovementPoints { get; set; }
    public double MaxMovementPoints { get; set; }
    public int Life { get; set; }
    public int MaxLife { get; set; }
    public int Attack { get; set; }
    public int Defense { get; set; }
    /// <summary>Experience at which a unit becomes a veteran, and at which it becomes elite.</summary>
    public const int VeteranAt = 3, EliteAt = 6;

    /// <summary>
    /// Earned by destroying armed enemies (Game.AwardExperience): 1 to 3 a kill, more for a
    /// stronger opponent, nothing for an unarmed one. Stops at EliteAt.
    /// </summary>
    public int Experience { get; set; }

    /// <summary>Experience of VeteranAt or more: +5 on its combat roll.</summary>
    public bool IsVeteran { get; set; }

    /// <summary>
    /// Experience of EliteAt: the veteran bonus, and +1 Power and +1 Toughness, which were
    /// added to Attack and Defense when the unit was promoted.
    /// </summary>
    public bool IsElite { get; set; }

    public string RankName => IsElite ? "Elite" : IsVeteran ? "Veteran" : "Regular";

    /// <summary>
    /// The name the unit's owner gave it at a promotion ("The Fighting Parrots"), or null. The player is asked at
    /// every promotion (NameUnitDialog); a computer power's unit is named from its commander's list (UnitNames).
    /// ENN reports use it. Saved by reflection like any plain property.
    /// </summary>
    public string? Designation { get; set; }

    /// <summary>
    /// What to call the unit on screen: its designation, or its type ("Patrol Boat"). Not GetName, which stays
    /// the type name because rules, pictures and the sprite table look units up by it.
    /// </summary>
    public string Title => string.IsNullOrWhiteSpace(Designation)
        ? System.Text.RegularExpressions.Regex.Replace(GetName(), "(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ")
        : Designation;
    public Orders CurrentOrders { get; set; }
    public bool IsSkippedThisTurn { get; set; }

    /// <summary>
    /// The city or base that keeps this unit (Upkeep): the one that built it, until it is
    /// rehomed. -1 for none. Not AirUnit.HomeBaseId, which only says which hangar an
    /// aircraft is parked in. A home that is no longer its owner's supports nothing.
    /// </summary>
    public int HomeStructureId { get; set; } = -1;

    // Set by Upkeep.Charge for the turn its owner could not pay for it
    public bool UnpaidGold { get; set; }
    public bool UnpaidOil { get; set; }
    public bool IsUnpaid => UnpaidGold || UnpaidOil;
    public bool IsOnSentry { get; set; }
    public bool IsSleeping { get; set; }

    // Sapper stance: while disrupting it is immobile, does not counter-attack, and cuts any
    // enemy supply line crossing its tile (auto-cleared when no line crosses it).
    public bool IsDisruptingSupply { get; set; }

    // The Transport or Carrier this unit is aboard, or null. A unit aboard is off the map
    // at (-1,-1) like any stored unit, stays in its owner's unit list, and is lost if the
    // vessel is (Game.PurgeLostCargo).
    public Unit CarriedBy { get; set; }

    public Unit()
    {
        CurrentOrders = new Orders();
        IsSkippedThisTurn = false;
        IsOnSentry = false;
        IsDisruptingSupply = false;
    }

    public abstract bool CanMoveOn(TerrainType terrain);

    public void WakeUp()
    {
        IsOnSentry = false;
        IsSleeping = false;
    }

    public string GetName()
    {
        return this.GetType().Name;
    }

    public void SkipThisTurn()
    {
        IsSkippedThisTurn = true;
    }

    public void Sleep()
    {
        IsSleeping = true;  // deep sleep: does NOT auto-wake on enemy sighting
    }

    public void SetSentry()
    {
        IsOnSentry = true;  // sentry: auto-wakes when enemies are spotted
    }

    public bool IsAsleep
    {
        get { return IsOnSentry || IsSleeping; }
    }

    // Legacy property names for backwards compatibility
    public int Power
    {
        get { return Attack; }
        set { Attack = value; }
    }

    public int MaxPower
    {
        get { return Attack; }
        set { Attack = value; }
    }

    public int Toughness
    {
        get { return Defense; }
        set { Defense = value; }
    }

    public int MaxToughness
    {
        get { return Defense; }
        set { Defense = value; }
    }

    public void AddExperience()
    {
        IsVeteran = true;
    }

    public bool CanEnterEnemyStructure(Tile tile)
    {
        if (tile.Structure == null)
            return true;
    
        // Can only enter enemy structures if they're destroyed...
        if (tile.Structure.OwnerId != OwnerId && tile.Structure.Life > 0)
        {
            // ...except Miners, which may enter an enemy mine to capture it.
            if (this is Miner && tile.Structure is Mine)
                return true;
            return false;
        }

        return true;
    }
}