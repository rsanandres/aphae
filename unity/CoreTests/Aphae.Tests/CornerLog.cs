namespace UnityEngine
{
    internal static class Debug
    {
        public static void LogWarning(string message) => System.Console.Error.WriteLine(message);
    }
}
