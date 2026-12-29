using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ModMapManager.Core;

namespace ModMapManager.App;

/// <summary>Something you asked for that is running or waiting its turn.</summary>
public sealed partial class Job(MainVm main, string text, IReadOnlyList<string> keys, bool refresh, Func<IProgress<Progress>, CancellationToken, Task<string?>> action)
{
    public string Text => text;
    /// <summary>What it's about. The first one is the action itself: asking for the same thing twice does it once.</summary>
    public IReadOnlyList<string> Keys => keys;
    public bool Refresh => refresh;
    public Func<IProgress<Progress>, CancellationToken, Task<string?>> Action => action;
    public TaskCompletionSource<bool> Done { get; } = new();
    /// <summary>For on/off switches: the position the switch was put in.</summary>
    public bool? TurnOn { get; init; }
    public string RemoveName => $"Don't do: {text}";
    [RelayCommand] void Remove() => main.Drop([this]);
}

/// <summary>
/// The queue. Jobs run one after another and never side by side: two of them changing the same Minecraft folder could
/// both set up Fabric or replace the same file, and Backups couldn't tell their changes apart.
/// </summary>
public sealed partial class MainVm
{
    readonly List<string> _results = [];
    Job? _current;
    CancellationTokenSource? _cancel;
    TaskCompletionSource _drained = new();

    public ObservableCollection<Job> Waiting { get; } = [];

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Idle))] bool _busy;
    [ObservableProperty] string _busyText = "";
    [ObservableProperty] double _busyValue;
    [ObservableProperty] bool _busyUnknown = true;
    [ObservableProperty] string _waitingText = "";

    public bool Idle => !Busy;
    public bool HasWaiting => Waiting.Count > 0;

    public bool IsWorking(string key) => _current?.Keys.Contains(key) == true;
    public bool IsWaiting(string key) => Waiting.Any(j => j.Keys.Contains(key));
    public bool IsPending(string key) => IsWorking(key) || IsWaiting(key);
    public bool? SwitchedTo(string key) => Waiting.Prepend(_current).LastOrDefault(j => j?.TurnOn is not null && j.Keys.Contains(key))?.TurnOn;

    /// <summary>Starts a job, or puts it in the queue. The result is true when it was done.</summary>
    Task<bool> Run(string text, Func<IProgress<Progress>, CancellationToken, Task<string?>> action, bool refresh = true, bool? turnOn = null, params string[] keys)
    {
        if (keys.Length > 0 && (_current?.Keys.FirstOrDefault() == keys[0] || Waiting.Any(j => j.Keys.FirstOrDefault() == keys[0]))) return Task.FromResult(false);
        var job = new Job(this, text, keys, refresh, action) { TurnOn = turnOn };
        if (Busy) { Waiting.Add(job); QueueChanged(); }
        else { _results.Clear(); Message = null; Busy = true; _drained = new(); _ = Work(job); }
        return job.Done.Task;
    }

    async Task Work(Job first)
    {
        var drained = _drained; // when the last job is done, whoever waited for it may start new work at once
        for (var job = first; job is not null;)
        {
            _current = job;
            BusyText = job.Text; BusyUnknown = true; BusyValue = 0;
            QueueChanged();
            var ok = await Do(job);
            var next = Waiting.FirstOrDefault();
            if (next is not null) Waiting.RemoveAt(0);
            _current = next;
            if (next is null) Busy = false;
            QueueChanged();
            job.Done.SetResult(ok);
            job = next;
        }
        drained.SetResult();
    }

    /// <summary>Does one job with progress, and turns every failure into a plain message. The rest of the queue goes on.</summary>
    async Task<bool> Do(Job job)
    {
        using var cancel = _cancel = new CancellationTokenSource();
        var ok = false;
        try
        {
            var progress = new Progress<Progress>(p => { if (_current != job) return; BusyText = p.Text; BusyUnknown = p.Fraction is null; BusyValue = (p.Fraction ?? 0) * 100; });
            if (await job.Action(progress, cancel.Token) is { } done) AddResult(done);
            ok = true;
        }
        catch (OperationCanceledException) { AddResult($"Cancelled: {job.Text}."); }
        catch (UserError e) { AddResult(e.Message, true); if (e.InnerException is not null) _s.Log(e); }
        catch (Exception e) { _s.Log(e); AddResult($"Something unexpected went wrong, and it was stopped. ({e.Message})", true); }
        if (job.Refresh)
            try { await Rescan(); }
            catch (Exception e) { _s.Log(e); AddResult($"The Minecraft folder couldn't be read. ({e.Message})", true); }
        _cancel = null;
        return ok;
    }

    /// <summary>Takes waiting jobs out of the queue.</summary>
    internal void Drop(IReadOnlyList<Job> jobs)
    {
        foreach (var j in jobs) if (Waiting.Remove(j)) j.Done.SetResult(false);
        QueueChanged();
    }

    [RelayCommand] void Cancel() => _cancel?.Cancel();
    [RelayCommand] void CancelAll() { Drop([.. Waiting]); Cancel(); }

    /// <summary>Buttons and switches of things in the queue show that they are.</summary>
    void QueueChanged()
    {
        WaitingText = Waiting.Count == 0 ? "" : $"Next ({Waiting.Count})";
        OnPropertyChanged(nameof(HasWaiting));
        foreach (var c in Cards) c.Update();
        foreach (var i in _items) i.QueueChanged();
        foreach (var p in Problems) p.QueueChanged();
        foreach (var b in BackupList) b.QueueChanged();
        OnPropertyChanged(nameof(CanPlay));
        OnPropertyChanged(nameof(CanUpdateAll));
        OnPropertyChanged(nameof(CanFixAll));
    }

    // ---- Messages ----

    /// <summary>One line for each finished job, so results don't push each other away while a queue is running.</summary>
    void AddResult(string text, bool error = false)
    {
        var bad = error || _results.Count > 0 && MessageIsError;
        if (!_results.Contains(text)) _results.Add(text);
        Message = string.Join("\n", _results);
        MessageIsError = bad;
        CanUndo = false;
        _undo = null;
    }

    void Say(string text, bool error = false) { _results.Clear(); AddResult(text, error); }
    [RelayCommand] void Dismiss() { _results.Clear(); Message = null; }
}
