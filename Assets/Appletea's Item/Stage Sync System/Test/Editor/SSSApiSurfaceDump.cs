using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AppleteaSystems.StageSyncSystem
{
    /// <summary>
    /// No.21 VRChat 未記載 API 洗い出し計画（段階 A・B）用 Editor スクリプト。
    /// VRC.SDK3.Network.Stats / VRC.SDKBase.Networking / VRCPlayerApi / BaseVRCVideoPlayer の
    /// public メンバーを決定的に列挙し、公式記載リストとの差分を Markdown 台帳へ出力する。
    /// </summary>
    public static class SSSApiSurfaceDump
    {
        private static readonly string[] TargetTypeNames =
        {
            "VRC.SDK3.Network.Stats",
            "VRC.SDKBase.Networking",
            "VRC.SDKBase.VRCPlayerApi",
            "VRC.SDK3.Video.Components.Base.BaseVRCVideoPlayer",
        };

        // 公式 Network Stats ドキュメント（creators.vrchat.com）記載メンバー（検算用：RoundTripTime は意図的に未記載扱い）
        private static readonly HashSet<string> OfficialStatsMembers = new HashSet<string>(StringComparer.Ordinal)
        {
            "FinalDelay",
            "RoundTripVariance",
            "Suffering",
            "TimeSinceLastUpdate",
            "LastUpdateTime",
            "SimTime",
        };

        [MenuItem("Tools/Stage Sync System/Test/Dump SDK API Surface (No.21)")]
        public static void DumpSdkApiSurface()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# SDK API Surface Dump (No.21 Stage A & B)");
            sb.AppendLine();
            sb.AppendLine($"- **Generated (UTC)**: `{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z`");
            sb.AppendLine($"- **Unity**: `{Application.unityVersion}`");
            sb.AppendLine("- **Filter**: `Public | Instance | Static | DeclaredOnly` (deterministic sort)");
            sb.AppendLine();

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            int totalUndocStats = 0;

            foreach (string fullName in TargetTypeNames)
            {
                Type targetType = FindTypeAcrossAssemblies(assemblies, fullName);
                sb.AppendLine($"## `{fullName}`");
                sb.AppendLine();

                if (targetType == null)
                {
                    sb.AppendLine("> Type not found in loaded assemblies.");
                    sb.AppendLine();
                    continue;
                }

                sb.AppendLine($"- **Assembly**: `{targetType.Assembly.GetName().Name}`");
                sb.AppendLine($"- **BaseType**: `{(targetType.BaseType != null ? targetType.BaseType.FullName : "null")}`");
                sb.AppendLine();
                sb.AppendLine("| Member | Kind | Scope | Signature | Audit Note |");
                sb.AppendLine("| :--- | :--- | :--- | :--- | :--- |");

                MemberInfo[] members = targetType
                    .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                    .Where(m => !IsPropertyAccessor(m))
                    .OrderBy(m => m.Name, StringComparer.Ordinal)
                    .ThenBy(m => m.MemberType.ToString(), StringComparer.Ordinal)
                    .ThenBy(m => FormatSignature(m), StringComparer.Ordinal)
                    .ToArray();

                foreach (MemberInfo m in members)
                {
                    string scope = IsStaticMember(m) ? "static" : "instance";
                    string sig = FormatSignature(m).Replace("|", "\\|");
                    string note = "";
                    if (fullName == "VRC.SDK3.Network.Stats")
                    {
                        if (OfficialStatsMembers.Contains(m.Name))
                        {
                            note = "Official";
                        }
                        else
                        {
                            note = "**[UNDOCUMENTED CANDIDATE]**";
                            totalUndocStats++;
                        }
                    }
                    sb.AppendLine($"| `{m.Name}` | `{m.MemberType}` | `{scope}` | `{sig}` | {note} |");
                }
                sb.AppendLine();
            }

            string outDir = Path.GetFullPath("docs/api-audit");
            Directory.CreateDirectory(outDir);
            string outPath = Path.Combine(outDir, "SSS_ApiSurfaceDump_sdk-3.10.5.md");
            File.WriteAllText(outPath, sb.ToString(), new UTF8Encoding(false));
            AssetDatabase.Refresh();
            Debug.Log($"[SSSApiSurfaceDump] Exported SDK API surface to '{outPath}' (Stats undocumented candidates={totalUndocStats}).");
        }

        private static Type FindTypeAcrossAssemblies(Assembly[] assemblies, string fullName)
        {
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type t = assemblies[i].GetType(fullName, false);
                if (t != null) return t;
            }
            return null;
        }

        private static bool IsPropertyAccessor(MemberInfo m)
        {
            return m is MethodInfo mi && mi.IsSpecialName && (mi.Name.StartsWith("get_", StringComparison.Ordinal) || mi.Name.StartsWith("set_", StringComparison.Ordinal));
        }

        private static bool IsStaticMember(MemberInfo m)
        {
            if (m is FieldInfo fi) return fi.IsStatic;
            if (m is PropertyInfo pi)
            {
                MethodInfo getter = pi.GetGetMethod(false);
                return getter != null && getter.IsStatic;
            }
            if (m is MethodInfo mi) return mi.IsStatic;
            if (m is EventInfo ei)
            {
                MethodInfo adder = ei.GetAddMethod(false);
                return adder != null && adder.IsStatic;
            }
            return false;
        }

        private static string FormatSignature(MemberInfo m)
        {
            if (m is FieldInfo fi) return $"{fi.FieldType.Name} {fi.Name}";
            if (m is PropertyInfo pi) return $"{pi.PropertyType.Name} {pi.Name}";
            if (m is MethodInfo mi)
            {
                string ps = string.Join(", ", mi.GetParameters().Select(p => $"{p.ParameterType.Name} {p.Name}"));
                return $"{mi.ReturnType.Name} {mi.Name}({ps})";
            }
            return m.Name;
        }
    }
}
