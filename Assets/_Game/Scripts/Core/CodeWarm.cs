using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace GlorifiedBody.Core
{
    /// <summary>
    /// The game's code compiled before play (round 546: the profile of a G18 fight showed Mono.JIT in the first combat frames, 20 ms in
    /// SoldierBrain.Update, 5 ms in the Invector FSM, 3 ms in MusicDirector). Mono compiles a method at its first call, so the first shot,
    /// bark, kill or power of a fight paid for it. The loading screen calls Run: it compiles every method of the game's own namespaces
    /// (GlorifiedBody, Invector) once in the session, a slice at a time. A build made with IL2CPP compiles ahead and needs none of this;
    /// the editor and a Mono build do.
    /// </summary>
    public static class CodeWarm
    {
        private static readonly string[] Namespaces = { "GlorifiedBody", "Invector" };

        /// <summary>The methods compiled so far (the loading screen's log).</summary>
        public static int Compiled { get; private set; }
        /// <summary>The session's code is compiled.</summary>
        public static bool Done { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // A domain reload drops the compiled code too: compile again.
            Done = false;
            Compiled = 0;
        }

        /// <summary>Compiles the game's methods; yields after each slice of budget milliseconds, so a loading screen can draw.</summary>
        public static System.Collections.IEnumerator Run(float budgetMs = 30f)
        {
            if (Done) yield break;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assembly game = typeof(CodeWarm).Assembly;
            Type[] types;
            try { types = game.GetTypes(); }
            catch (ReflectionTypeLoadException e) { types = Array.FindAll(e.Types, t => t != null); }
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            foreach (Type type in types)
            {
                if (type == null || type.ContainsGenericParameters || type.IsInterface) continue;
                string ns = type.Namespace ?? "";
                if (Array.FindIndex(Namespaces, n => ns.StartsWith(n, StringComparison.Ordinal)) < 0) continue;
                foreach (MethodBase m in Methods(type, all))
                {
                    if (m.IsAbstract || m.ContainsGenericParameters || (m.IsConstructor && m.IsStatic) || m.GetMethodBody() == null) continue;
                    try
                    {
                        RuntimeHelpers.PrepareMethod(m.MethodHandle);
                        Compiled++;
                    }
                    catch (Exception) { } // a method the runtime will not compile ahead (an extern, a special case): it compiles at its call
                    if (clock.Elapsed.TotalMilliseconds > budgetMs)
                    {
                        yield return null;
                        clock.Restart();
                    }
                }
            }
            Done = true;
        }

        private static System.Collections.Generic.IEnumerable<MethodBase> Methods(Type type, BindingFlags flags)
        {
            foreach (MethodInfo m in type.GetMethods(flags)) yield return m;
            foreach (ConstructorInfo c in type.GetConstructors(flags)) yield return c;
        }
    }
}
