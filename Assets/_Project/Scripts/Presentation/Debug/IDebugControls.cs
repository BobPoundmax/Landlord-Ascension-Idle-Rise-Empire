namespace Landlord.UI
{
    /// <summary>
    /// Debug-only commands (08 §8.3 / S2-11). Implemented by GameRoot; the panel never writes GameState itself.
    /// Wired only under DEVELOPMENT_BUILD or in the Editor.
    /// </summary>
    public interface IDebugControls
    {
        float SpeedScale { get; }
        void ToggleSpeed();
        void DebugAddCash(double amount);
        void DebugSkipHours(double hours);
        void ResetProgress();
        string DebugExportSave();
        bool DebugImportSave(string text, out string error);
    }
}
