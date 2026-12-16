using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using EchoData.Dialogue;
using Echosync.Core;
using Echosync.Core.Game;
using Echosync.Core.Identity;
using Lumina.Data;
using Lumina.Text.ReadOnly;

namespace Echosync.Game;

// Lines come from the speaking NPC's ENpcData (echodata), not from the event: EventState1/2 are empty during Talk (T10).
public sealed class LineCandidateSource : ILineCandidateSource
{
    public const int MaxCachedNpcs = 256;

    private readonly INpcDialogueLookup _lookup;
    private readonly ISeStringEvaluator _evaluator;
    private readonly Language _language;
    private readonly ICoreLog _log;
    private readonly Dictionary<string, IReadOnlyList<LineCandidate>> _cache = new(StringComparer.Ordinal);

    public LineCandidateSource(IDataManager dataManager, ISeStringEvaluator evaluator, ICoreLog log)
    {
        _lookup = new NpcDialogueLookup(dataManager.Excel);
        _language = dataManager.Language.ToLumina();
        _evaluator = evaluator;
        _log = log;
    }

    public IReadOnlyList<LineCandidate> GetCandidates(DialogueContext dialogue)
    {
        if (dialogue.NpcBaseId == 0)
            return [];

        // Rows are evaluated for the local character (name, gender), so a character switch needs its own entry.
        var cacheKey = $"{dialogue.NpcBaseId}|{_language}|{dialogue.Character.Full}";
        if (_cache.TryGetValue(cacheKey, out var cached))
            return cached;

        var candidates = Load(dialogue.NpcBaseId);
        if (_cache.Count >= MaxCachedNpcs)
            _cache.Clear();
        _cache[cacheKey] = candidates;
        return candidates;
    }

    private IReadOnlyList<LineCandidate> Load(uint npcBaseId)
    {
        try
        {
            var dialogue = _lookup.GetLines(npcBaseId, _language);
            if (!dialogue.NpcFound)
                _log.Info(nameof(Load), $"ENpcBase {npcBaseId} not found");
            if (dialogue.UnresolvedRefs.Count > 0)
                _log.Info(nameof(Load), $"ENpcBase {npcBaseId} unresolved: {string.Join(", ", dialogue.UnresolvedRefs.Select(r => r.ToString("X8")))}");
            foreach (var diagnostic in dialogue.Diagnostics)
                _log.Info(nameof(Load), $"ENpcBase {npcBaseId} {diagnostic}");

            var candidates = new List<LineCandidate>(dialogue.Lines.Count);
            foreach (var line in dialogue.Lines)
            {
                var text = Evaluate(line.Text);
                if (CandidateTextFilter.IsSpeakable(text))
                    candidates.Add(new LineCandidate(line.RowKey, text));
            }
            _log.Debug(nameof(Load), $"ENpcBase {npcBaseId} {_language}: {candidates.Count} candidates of {dialogue.Lines.Count} rows");
            return candidates;
        }
        catch (Exception ex)
        {
            _log.Error(nameof(Load), $"loading candidates of ENpcBase {npcBaseId} failed: {ex.Message}");
            return [];
        }
    }

    private string Evaluate(ReadOnlySeString text) =>
        text.IsEmpty ? string.Empty : _evaluator.Evaluate(text).ExtractText();
}
