using System.Globalization;
using System.Text.Json.Nodes;

namespace XiaoheiDesktopPet.Services;

public sealed class TypingProgress
{
    private const string SectionName = "typing";
    private const string TotalProperty = "total";
    private const string DaysProperty = "days";
    private const string DayFormat = "yyyy-MM-dd";
    private static readonly TimeSpan LongestUnsaved = TimeSpan.FromSeconds(30);

    private readonly ProgressStore _store;
    private readonly TimeProvider _time;
    private readonly Dictionary<DateOnly, long> _days = new();
    // Kept whole, so fields a newer version added to this section survive.
    private JsonObject _data = new();
    private long _revision;
    private long? _unsavedSince;
    private DateOnly _announcedDay;

    public long Total { get; private set; }

    public long Today => _days.GetValueOrDefault(LocalDay);

    public event Action? Changed;

    public TypingProgress(ProgressStore store, TimeProvider time)
    {
        _store = store;
        _time = time;
        _announcedDay = LocalDay;
        Load();
    }

    public void CountKey()
    {
        DateOnly day = LocalDay;
        _days[day] = ProgressStore.Increment(_days.GetValueOrDefault(day));
        Total = ProgressStore.Increment(Total);
        _unsavedSince ??= _time.GetTimestamp();
        Changed?.Invoke();
    }

    public void Reset()
    {
        _days.Clear();
        Total = 0;
        _unsavedSince ??= _time.GetTimestamp();
        Save();
        Changed?.Invoke();
    }

    // The longest wait, unlike a debounce, cannot be postponed by steady typing.
    public void Tick()
    {
        if ((_unsavedSince is long since) && (_time.GetElapsedTime(since) >= LongestUnsaved))
        {
            Save();
        }

        DateOnly day = LocalDay;
        if (day != _announcedDay)
        {
            _announcedDay = day;
            Changed?.Invoke();
        }
    }

    public void Save()
    {
        if (_unsavedSince == null)
        {
            return;
        }

        var days = new JsonObject();
        foreach ((DateOnly day, long count) in _days.OrderBy(entry => entry.Key))
        {
            days[day.ToString(DayFormat, CultureInfo.InvariantCulture)] = count;
        }

        _data[TotalProperty] = Total;
        _data[DaysProperty] = days;
        _store.TrySave(SectionName, _revision, _data, out ProgressSection current);
        _revision = current.Revision;
        _unsavedSince = null;
    }

    private DateOnly LocalDay => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    private void Load()
    {
        ProgressSection section = _store.Read(SectionName);
        _revision = section.Revision;
        _data = section.Data;
        Total = ProgressStore.ReadCount(_data[TotalProperty]);
        if (_data[DaysProperty] is not JsonObject days)
        {
            return;
        }

        foreach ((string name, JsonNode? count) in days)
        {
            if (DateOnly.TryParseExact(
                name, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly day))
            {
                _days[day] = ProgressStore.ReadCount(count);
            }
        }
    }
}
