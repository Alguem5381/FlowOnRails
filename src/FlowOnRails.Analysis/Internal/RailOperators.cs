using System.Collections.Generic;

namespace FlowOnRails.Analysis.Internal;

// Only library-owned methods may reach this catalog. New operators require an
// explicit model instead of acquiring semantics from a spelling convention.
internal static class RailOperators
{
    internal static readonly IReadOnlyDictionary<string, string> Instance = new Dictionary<string, string>
    {
        ["TryUnwrap"] = "TryUnwrap",
        ["Map"] = "Map",
        ["Select"] = "Map",
        ["SelectMany"] = "SelectMany",
        ["Bind"] = "Bind",
        ["Check"] = "Check",
        ["Ensure"] = "Ensure",
        ["Tap"] = "Tap",
        ["TapIf"] = "TapIf",
        ["TapError"] = "TapError",
        ["MapError"] = "MapError",
        ["Recover"] = "Recover",
        ["RecoverWith"] = "RecoverWith",
        ["Match"] = "Match"
    };

    internal static readonly IReadOnlyDictionary<string, string> Async = new Dictionary<string, string>
    {
        ["MapAsync"] = "Map",
        ["BindAsync"] = "Bind",
        ["BindValueTaskAsync"] = "Bind",
        ["CheckAsync"] = "Check",
        ["EnsureAsync"] = "Ensure",
        ["TapAsync"] = "Tap",
        ["TapIfAsync"] = "TapIf",
        ["TapErrorAsync"] = "TapError",
        ["MapErrorAsync"] = "MapError",
        ["RecoverAsync"] = "Recover",
        ["RecoverWithAsync"] = "RecoverWith",
        ["MatchAsync"] = "Match"
    };
}
