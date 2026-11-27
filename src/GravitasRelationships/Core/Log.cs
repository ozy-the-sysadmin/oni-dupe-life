using System;
using System.Collections.Generic;

namespace GravitasRelationships.Core
{
    /// <summary>Logging. Never Debug.LogError: the game treats an error log as a crash.</summary>
    internal static class Log
    {
        private const string Prefix = "[GravitasRelationships] ";
        private static readonly HashSet<string> reportedOnce = new HashSet<string>();

        public static void Info(string message) => Debug.Log(Prefix + message);

        public static void Warn(string message) => Debug.LogWarning(Prefix + message);

        /// <summary>Logs a failure once per key, so a patch that throws every frame cannot flood the log.</summary>
        public static void WarnOnce(string key, Exception e)
        {
            if (reportedOnce.Add(key))
            {
                Debug.LogWarning(Prefix + key + " failed (reported once): " + e);
            }
        }
    }
}
