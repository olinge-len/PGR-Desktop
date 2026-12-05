namespace PGRDesktop.App
{
    /// <summary>
    /// Window operations the application shell needs. Implementations must be safe to call
    /// from any platform and must never block system shortcuts or request elevation.
    /// </summary>
    public interface IWindowController
    {
        void SetFullScreen(bool value);

        void Minimize();
    }

    /// <summary>Safe no-op controller used in the editor and on unsupported platforms.</summary>
    public sealed class NoopWindowController : IWindowController
    {
        public void SetFullScreen(bool value)
        {
        }

        public void Minimize()
        {
        }
    }
}
