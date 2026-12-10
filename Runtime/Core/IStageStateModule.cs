namespace Lumiscore.Core
{
    public interface IStageStateModule
    {
        /// <summary>
        /// Returns the display name shown for this module (e.g. Timeline track name).
        /// </summary>
        string GetName();
    }
}
