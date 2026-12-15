using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace MusicTerm.Tests
{
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class TestAttribute : Attribute { public string? Skip { get; set; } }

    public sealed class AssertException : Exception { public AssertException(string m) : base(m) { } }

    public static class Assert
    {
        public static void True(bool cond, string? msg = null) { if (!cond) throw new AssertException(msg ?? "expected true"); }
        public static void False(bool cond, string? msg = null) { if (cond) throw new AssertException(msg ?? "expected false"); }
        public static void Equal<T>(T expected, T actual, string? msg = null)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new AssertException($"{msg ?? "not equal"}: expected <{expected}> but was <{actual}>");
        }
        public static void Equal<T>(T[] expected, T[] actual, string? msg = null)
        {
            if (!System.Linq.Enumerable.SequenceEqual(expected, actual))
                throw new AssertException($"{msg ?? "sequences differ"}: expected [{string.Join(", ", expected)}] but was [{string.Join(", ", actual)}]");
        }
        public static void Near(double expected, double actual, double tol, string? msg = null)
        {
            if (Math.Abs(expected - actual) > tol)
                throw new AssertException($"{msg ?? "not near"}: expected {expected} +/- {tol} but was {actual}");
        }
        public static void NotNull(object? o, string? msg = null) { if (o == null) throw new AssertException(msg ?? "expected non-null"); }
        public static void Contains(string needle, string haystack, string? msg = null)
        { if (!haystack.Contains(needle, StringComparison.Ordinal)) throw new AssertException($"{msg ?? "missing text"}: <{needle}> not in <{haystack}>"); }
        public static void Throws<T>(Action a) where T : Exception
        {
            try { a(); } catch (T) { return; }
            throw new AssertException($"expected {typeof(T).Name}");
        }
    }

    public sealed class TempDir : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mt-test-" + Guid.NewGuid().ToString("N")[..10]);
        public TempDir() { Directory.CreateDirectory(Path); }
        public string File(string name, string content = "")
        {
            var p = System.IO.Path.Combine(Path, name);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(p)!);
            System.IO.File.WriteAllText(p, content);
            return p;
        }
        public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
    }

    public static class Program
    {
        public static int Main(string[] args)
        {
            string? filter = args.Length > 0 ? args[0] : null;
            int pass = 0, fail = 0, skip = 0;
            var failures = new List<string>();
            var sw = Stopwatch.StartNew();

            foreach (var type in typeof(Program).Assembly.GetTypes())
            {
                foreach (var m in type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance))
                {
                    var attr = m.GetCustomAttribute<TestAttribute>();
                    if (attr == null) continue;
                    string name = type.Name + "." + m.Name;
                    if (filter != null && !name.Contains(filter, StringComparison.OrdinalIgnoreCase)) continue;
                    if (attr.Skip != null) { skip++; Console.WriteLine($"  SKIP  {name}  ({attr.Skip})"); continue; }
                    try
                    {
                        var inst = m.IsStatic ? null : Activator.CreateInstance(type);
                        m.Invoke(inst, null);
                        pass++;
                        Console.WriteLine($"  ok    {name}");
                    }
                    catch (TargetInvocationException tie)
                    {
                        fail++;
                        var e = tie.InnerException ?? tie;
                        Console.WriteLine($"  FAIL  {name}\n        {e.GetType().Name}: {e.Message}");
                        failures.Add(name);
                    }
                }
            }
            Console.WriteLine($"\n{pass} passed, {fail} failed, {skip} skipped in {sw.Elapsed.TotalSeconds:0.0}s");
            return fail == 0 ? 0 : 1;
        }
    }
}
