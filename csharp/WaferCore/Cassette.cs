namespace WaferCore;

/// <summary>
/// A wafer cassette (FOUP-like carrier) with 25 slots.
/// </summary>
public class Cassette
{
    public const int SlotCount = 25;

    // Wafer? means a slot can be null (empty slot).
    private readonly Wafer?[] _slots = new Wafer?[SlotCount];

    public string CassetteId { get; }

    public Cassette(string cassetteId)
    {
        CassetteId = cassetteId;
    }

    /// <summary>
    /// Indexer: cassette[1] returns the wafer in slot 1 (slots are 1-based).
    /// </summary>
    public Wafer? this[int slot]
    {
        get
        {
            if (slot < 1 || slot > SlotCount)
                throw new ArgumentOutOfRangeException(nameof(slot), "Slot must be between 1 and 25.");
            return _slots[slot - 1];
        }
    }

    /// <summary>
    /// Only the slots that actually contain a wafer (LINQ filters out nulls).
    /// </summary>
    public IEnumerable<Wafer> Wafers => _slots.OfType<Wafer>();

    /// <summary>
    /// Fills the first 'waferCount' slots with new wafers; the rest stay empty.
    /// </summary>
    public void Load(int waferCount)
    {
        if (waferCount < 0 || waferCount > SlotCount)
            throw new ArgumentOutOfRangeException(nameof(waferCount), "Wafer count must be between 0 and 25.");

        for (int i = 0; i < SlotCount; i++)
        {
            _slots[i] = i < waferCount ? new Wafer(i + 1) : null;
        }
    }

    /// <summary>
    /// The next wafer that is still waiting to be processed, or null if none.
    /// </summary>
    public Wafer? GetNextWaiting()
    {
        return Wafers.FirstOrDefault(w => w.State == WaferState.Waiting);
    }

    public int CountByState(WaferState state)
    {
        return Wafers.Count(w => w.State == state);
    }

    /// <summary>
    /// One-line summary such as: Cassette C01 [5/25 wafers] Waiting: 4, Done: 1
    /// </summary>
    public string Summary()
    {
        var parts = Wafers
            .GroupBy(w => w.State)
            .OrderBy(g => g.Key)
            .Select(g => $"{g.Key}: {g.Count()}");

        return $"Cassette {CassetteId} [{Wafers.Count()}/{SlotCount} wafers] " + string.Join(", ", parts);
    }
}