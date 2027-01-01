namespace UIDepthInspector.Editor.Benchmark
{
    public static class CaseKind
    {
        public const string GhostBlocker = "ghost_blocker";
        public const string Occlusion = "occlusion";
        public const string CanvasGroupBlock = "canvas_group_block";
        public const string MissingSprite = "missing_sprite";
        public const string NestedLabel = "nested_label";
        public const string BenignOverlay = "benign_overlay";
        public const string Modal = "modal";
    }

    /// <summary>
    /// Labels a case from observed clicks only. Milfoy's diagnostic flags are never consulted.
    /// </summary>
    public static class UICaseClassifier
    {
        public const string ConfirmedFailure = "confirmed_failure";
        public const string IntentionalBlock = "intentional_block";
        public const string RedundantHit = "redundant_hit";
        public const string ConfigurationWarning = "configuration_warning";
        public const string NoEffect = "no_effect";
        public const string Invalid = "invalid";

        public static string Classify(string kind, bool intentional, string expected,
            string before, string injected, string injectedTopHit, string reverted)
        {
            // The button must work without the change, and work again once it is undone.
            if (before != expected || reverted != expected)
                return Invalid;
            if (injected != expected)
                return intentional ? IntentionalBlock : ConfirmedFailure;
            if (injectedTopHit != expected)
                return RedundantHit;
            return kind == CaseKind.MissingSprite ? ConfigurationWarning : NoEffect;
        }
    }
}
