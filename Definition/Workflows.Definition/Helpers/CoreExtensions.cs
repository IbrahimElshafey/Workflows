using System.Reflection;

namespace Workflows.Authoring.Helpers
{
    public static class CoreExtensions
    {
        internal static BindingFlags DeclaredWithinTypeFlags() => BindingFlags.DeclaredOnly |
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.Static |
            BindingFlags.Instance;
    }
}
