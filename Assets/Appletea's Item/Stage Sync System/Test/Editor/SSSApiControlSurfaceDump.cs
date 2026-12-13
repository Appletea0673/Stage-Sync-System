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
    /// No.21 拡張: IK省略・補間バッファ周りの「制御系」未記載APIが存在するか探索する。
    /// 読み込まれている VRC 系アセンブリの全 public 型を走査し、
    /// 型名またはメンバー名にキーワードを含むものを Markdown へ出力する（読み取り専用）。
    /// Assets/Editor/ に置いて Tools > Stage Sync System > Test > Dump SDK Control Surface を実行。
    /// </summary>
    public static class SSSApiControlSurfaceDump
    {
        private static readonly string[] Keywords =
        {
            "IK", "Interpolation", "Interpolate", "Buffer", "Priority", "Quality",
            "Culling", "Group", "Delay", "Interval", "UpdateRate", "TickRate",
            "AvatarSync", "SyncRate", "LOD", "Sleep", "Throttle",
        };

        [MenuItem("Tools/Stage Sync System/Test/Dump SDK Control Surface (No.21 ext)")]
        public static void DumpSdkControlSurface()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# SDK Control Surface Dump (No.21 extension)");
            sb.AppendLine();
            sb.AppendLine($"- **Generated (UTC)**: `{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z`");
            sb.AppendLine($"- **Unity**: `{Application.unityVersion}`");
            sb.AppendLine($"- **Keywords**: {string.Join(", ", Keywords)}");
            sb.AppendLine();

            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies()
                .Where(a =>
                {
                    string n = a.GetName().Name;
                    return n.StartsWith("VRC", StringComparison.OrdinalIgnoreCase)
                        || n.IndexOf("Udon", StringComparison.OrdinalIgnoreCase) >= 0;
                })
                .OrderBy(a => a.GetName().Name, StringComparer.Ordinal)
                .ToArray();

            sb.AppendLine("## Scanned assemblies");
            sb.AppendLine();
            foreach (Assembly a in assemblies) sb.AppendLine($"- `{a.GetName().Name}`");
            sb.AppendLine();

            int hitTypes = 0, hitMembers = 0;
            foreach (Assembly asm in assemblies)
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }

                foreach (Type t in types.OrderBy(t => t.FullName, StringComparer.Ordinal))
                {
                    if (!t.IsPublic && !t.IsNestedPublic) continue;
                    bool typeHit = Keywords.Any(k => t.Name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0);

                    MemberInfo[] members = t
                        .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                        .Where(m => !m.Name.StartsWith("get_", StringComparison.Ordinal)
                                 && !m.Name.StartsWith("set_", StringComparison.Ordinal)
                                 && !m.Name.StartsWith("_", StringComparison.Ordinal))
                        .Where(m => typeHit || Keywords.Any(k => m.Name.IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0))
                        .OrderBy(m => m.Name, StringComparer.Ordinal)
                        .ToArray();

                    if (members.Length == 0 && !typeHit) continue;
                    hitTypes++;
                    sb.AppendLine($"## `{t.FullName}` ({asm.GetName().Name})");
                    sb.AppendLine();
                    sb.AppendLine("| Member | Kind | Scope | Signature |");
                    sb.AppendLine("| :--- | :--- | :--- | :--- |");
                    foreach (MemberInfo m in members)
                    {
                        hitMembers++;
                        string scope = IsStatic(m) ? "static" : "instance";
                        sb.AppendLine($"| `{m.Name}` | `{m.MemberType}` | `{scope}` | `{FormatSignature(m)}` |");
                    }
                    sb.AppendLine();
                }
            }

            sb.AppendLine($"- **Hit types**: {hitTypes}");
            sb.AppendLine($"- **Hit members**: {hitMembers}");

            string dir = Path.Combine(Application.dataPath, "..", "Temp");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, "SSS_ApiControlSurfaceDump.md");
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            Debug.Log($"[SSS-ApiDump] Control surface written: {path} (types={hitTypes}, members={hitMembers})");
            EditorUtility.RevealInFinder(path);
        }

        private static bool IsStatic(MemberInfo m)
        {
            switch (m)
            {
                case MethodInfo mi: return mi.IsStatic;
                case PropertyInfo pi: return (pi.GetMethod ?? pi.SetMethod)?.IsStatic ?? false;
                case FieldInfo fi: return fi.IsStatic;
                case EventInfo ei: return ei.AddMethod?.IsStatic ?? false;
                default: return false;
            }
        }

        private static string FormatSignature(MemberInfo m)
        {
            switch (m)
            {
                case MethodInfo mi:
                    return $"{mi.ReturnType.Name} {mi.Name}({string.Join(", ", mi.GetParameters().Select(p => p.ParameterType.Name + " " + p.Name))})";
                case PropertyInfo pi:
                    return $"{pi.PropertyType.Name} {pi.Name} {{ {(pi.CanRead ? "get; " : "")}{(pi.CanWrite ? "set; " : "")}}}";
                case FieldInfo fi:
                    return $"{fi.FieldType.Name} {fi.Name}";
                default:
                    return m.Name;
            }
        }
    }
}
