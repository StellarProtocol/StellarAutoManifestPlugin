using Stellar.Abstractions.Services;

namespace Stellar.AutoManifest;

/// <summary>
/// "Reset stored" (approved ⑭): a Neutral pill right after "+ Add target" on the TARGETS action bar, shown only while at
/// least one row has an ACTIVE mark (stored, current character + season) and recessed during a run. Click → the main
/// window's modal confirm, always asked. Confirmed → every row forgets the mark copies of THIS character + season (plus
/// any copy stored this session whose uuid is still unresolved), so those rows go back to waiting and the next run looks
/// for them again.
/// <para>The pocket is never touched: nothing is discarded, no slot freed. The imprints simply stop being plugin copies,
/// so the pocket window drops their "target …" tag and a capped "Keep better rolls" (spec ⑫) never counts or swaps them —
/// they are now "imprints you already had". Copies of OTHER characters / seasons (inactive here, Plugin.StoredMarks.cs)
/// are kept: we can't see those pockets, and the player only asked about this one.</para>
/// </summary>
public sealed partial class Plugin
{
    // Rows with an active mark — cached on the marks / targets versions (every mark flip bumps one of them), so the bar's
    // visibility predicate is two int compares per frame.
    private int _storedRowsN, _storedRowsMarksVer = -1, _storedRowsTargetsVer = -1;

    private int StoredRowCount()
    {
        if (_storedRowsMarksVer == _marksVer && _storedRowsTargetsVer == _targetsVer) return _storedRowsN;
        _storedRowsMarksVer = _marksVer; _storedRowsTargetsVer = _targetsVer;
        int n = 0;
        foreach (var t in _targets) if (t.Stored) n++;
        return _storedRowsN = n;
    }

    private bool ResetStoredShown() => StoredRowCount() > 0;

    private void OnResetStoredClicked()
    {
        if (Running) return;
        int n = StoredRowCount();
        if (n == 0) return;
        _confirm.Show(new ConfirmRequest(_loc.T(KeyResetTitle),
            n == 1 ? _loc.T(KeyResetBodyOne) : _loc.TFormat(KeyResetBodyMany, n), ResetStoredMarks)
        {
            ConfirmLabel = _loc.T(KeyResetConfirm), CancelLabel = _loc.T(KeyCancel), Severity = ConfirmSeverity.Primary,
            // the card's emphasis line is bold TMP text — a <color> span makes it amber (Plugin.Special.cs Amber)
            Emphasis = Amber(_loc.T(n == 1 ? KeyResetWarnOne : KeyResetWarnMany)),
        });
    }

    // Confirmed. Re-checked live: a run may have started while the card was open. One-shot click path, so the RemoveAll
    // closure is fine here (Plugin-Performance-Rules covers hot paths only).
    private void ResetStoredMarks()
    {
        if (Running) return;
        string ch = _st.Valid ? _st.CharId : string.Empty;
        int season = _st.Valid ? _st.SeasonId : -1;
        bool here = KnownChar(ch);
        int rows = 0, dropped = 0;
        foreach (var t in _targets)
        {
            if (!t.HasMark) continue;
            int gone = t.Copies.RemoveAll(c => c.Uuid == 0 || c.Active || (here && c.Char == ch && c.Season == season));
            if (gone == 0) continue;
            dropped += gone;
            rows++;
            t.RecomputeBest(_catalog);
        }
        _pendingMark = -1;   // its copy (uuid 0) went with the rest
        _pocketBefore = null;
        _services.Log.Info($"[AutoManifest] reset stored: {dropped} copies on {rows} targets forgotten (char={ch} season={season}); "
                           + "pocket untouched");
        SaveTargets();
        MarksChanged();          // versions bump → reach re-runs, badges redraw, the pill hides
        RefreshPocketView();     // "target …" tags go (keyed on _marksVer; no-op while the pocket window is closed)
        _pocketWindow?.MarkDirty();
    }
}
