using System;
using System.Collections.Generic;
using System.Linq;
using WinterSsh.Remote;

namespace WinterSsh.Card;

/// <summary>
/// Everything the card shows, updated from two threads (keys on the main thread, the server query in the
/// background). Each change bumps <see cref="Version"/> so the card knows when to redraw.
/// </summary>
public sealed class CardState
{
    /// <summary>Placeholder until the server tells us the folder.</summary>
    public const string DirectoryPlaceholder = "cd ‹last folder›";

    /// <summary>Placeholder until the server tells us the tool.</summary>
    public const string ToolPlaceholder = "‹last AI tool, resumed›";

    private readonly object _gate = new();
    private readonly Dictionary<StepKind, bool> _toggles = new() { [StepKind.ChangeDirectory] = true, [StepKind.StartTool] = true };
    private ProbeResult _probe = new(ProbeOutcome.Pending);
    private int _selected;
    private int _version;

    /// <summary>Creates the state for a session that ended with <paramref name="exitCode"/>.</summary>
    public CardState(string host, string connectCommand, int exitCode)
    {
        Host = host;
        ConnectCommand = connectCommand;
        ExitCode = exitCode;
    }

    /// <summary>Destination as typed (e.g. <c>myserver</c>).</summary>
    public string Host { get; }

    /// <summary>The ssh call shown in the first row.</summary>
    public string ConnectCommand { get; }

    /// <summary>Exit code of the ssh session that ended.</summary>
    public int ExitCode { get; }

    /// <summary>Changes whenever anything visible changed.</summary>
    public int Version
    {
        get
        {
            lock (_gate)
            {
                return _version;
            }
        }
    }

    /// <summary>Latest server answer.</summary>
    public ProbeResult Probe
    {
        get
        {
            lock (_gate)
            {
                return _probe;
            }
        }
    }

    /// <summary>Index of the selected row among the switchable rows.</summary>
    public int SelectedIndex
    {
        get
        {
            lock (_gate)
            {
                return _selected;
            }
        }
    }

    /// <summary>The steps currently switched on.</summary>
    public RestoreSelection Selection
    {
        get
        {
            lock (_gate)
            {
                return new RestoreSelection(_toggles[StepKind.ChangeDirectory], _toggles[StepKind.StartTool]);
            }
        }
    }

    /// <summary>The rows to show, derived from the server answer and the toggles.</summary>
    public IReadOnlyList<CardRow> Rows
    {
        get
        {
            lock (_gate)
            {
                return BuildRows();
            }
        }
    }

    /// <summary>Stores a new server answer.</summary>
    public void SetProbe(ProbeResult probe)
    {
        lock (_gate)
        {
            _probe = probe;
            _selected = Math.Clamp(_selected, 0, Math.Max(0, SwitchableCount() - 1));
            _version++;
        }
    }

    /// <summary>Moves the selection by <paramref name="delta"/> rows (wrapping).</summary>
    public void MoveSelection(int delta)
    {
        lock (_gate)
        {
            int count = SwitchableCount();
            if (count > 0)
            {
                _selected = ((_selected + delta) % count + count) % count;
                _version++;
            }
        }
    }

    /// <summary>Flips the selected row.</summary>
    public void ToggleSelected()
    {
        lock (_gate)
        {
            ToggleSwitchable(_selected);
        }
    }

    /// <summary>Flips switchable row number <paramref name="index"/> (0-based) and selects it.</summary>
    public void ToggleAt(int index)
    {
        lock (_gate)
        {
            if (index < SwitchableCount())
            {
                _selected = index;
                ToggleSwitchable(index);
            }
        }
    }

    /// <summary>Short description of what a restore will do, e.g. <c>ssh myserver → cd ~/x → agy -c</c>.</summary>
    public string Summary =>
        string.Join(" → ", Rows.Where(r => r.IsOn).Select(r => r.Text));

    private void ToggleSwitchable(int index)
    {
        List<CardRow> switchable = BuildRows().Where(r => !r.IsLocked).ToList();
        if (index >= 0 && index < switchable.Count)
        {
            StepKind kind = switchable[index].Kind;
            _toggles[kind] = !_toggles[kind];
            _version++;
        }
    }

    private int SwitchableCount() => BuildRows().Count(r => !r.IsLocked);

    private List<CardRow> BuildRows()
    {
        var rows = new List<CardRow> { new(StepKind.Connect, ConnectCommand, IsOn: true, IsPlaceholder: false) };
        switch (_probe.Outcome)
        {
            case ProbeOutcome.Found:
                RemoteState state = _probe.State!;
                if (state.Directory is { } directory && directory != "~")
                {
                    rows.Add(new CardRow(StepKind.ChangeDirectory, "cd " + directory, _toggles[StepKind.ChangeDirectory], false));
                }

                if (state.ResumeCommand is { } tool)
                {
                    rows.Add(new CardRow(StepKind.StartTool, tool, _toggles[StepKind.StartTool], false));
                }

                break;

            case ProbeOutcome.Pending:
            case ProbeOutcome.Unreachable:
                rows.Add(new CardRow(StepKind.ChangeDirectory, DirectoryPlaceholder, _toggles[StepKind.ChangeDirectory], true));
                rows.Add(new CardRow(StepKind.StartTool, ToolPlaceholder, _toggles[StepKind.StartTool], true));
                break;
        }

        return rows;
    }
}
