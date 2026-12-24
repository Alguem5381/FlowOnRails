namespace FlowOnRails.Analysis.Internal;

// Work limits belong to one root analysis, including its concrete callees and
// exceptional continuations. Codec limits separately bound untrusted payloads.
internal static class AnalysisLimits
{
    internal const int BlockVisits = 4096;
    internal const int ControlFlowDepth = 32;
    internal const int CallContexts = 256;
    internal const int RecursiveIterations = 16;
    internal const int CallableTargets = 16;
    internal const int GuardedAlternatives = 16;
    internal const int GuardedGraphBlocks = 128;
    internal const int EncodedValueDepth = 32;
    internal const int EncodedTypeDepth = 32;
    internal const int EncodedCollectionLength = 4096;
}
