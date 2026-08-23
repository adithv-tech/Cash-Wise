using System;
using System.Collections.Generic;
using System.Globalization;

namespace Islebound.Tests
{
    public sealed class AssertionException : Exception
    {
        public AssertionException(string message) : base(message) { }
    }

    /// <summary>
    /// A tiny xUnit-shaped runner. The core assembly has no test-framework dependency, and this
    /// keeps it that way — the suite is an ordinary console program that exits non-zero on
    /// failure, so it drops straight into CI.
    /// </summary>
    public sealed class TestRunner
    {
        private readonly List<string> failures = new List<string>();
        private string suite = "general";
        private int passed;

        public int Passed { get { return passed; } }

        public int Failed { get { return failures.Count; } }

        public void Suite(string name)
        {
            suite = name;
            Console.WriteLine();
            Console.WriteLine("── " + name);
        }

        public void Test(string name, Action body)
        {
            try
            {
                body();
                passed++;
                Console.WriteLine("  PASS  " + name);
            }
            catch (Exception exception)
            {
                string message = suite + " › " + name + ": " + exception.Message;
                failures.Add(message);
                Console.WriteLine("  FAIL  " + name);
                Console.WriteLine("        " + exception.Message);
            }
        }

        public int Report()
        {
            Console.WriteLine();
            Console.WriteLine(new string('─', 60));

            if (failures.Count == 0)
            {
                Console.WriteLine(
                    passed.ToString(CultureInfo.InvariantCulture) + " passed, 0 failed.");
                return 0;
            }

            Console.WriteLine(
                passed.ToString(CultureInfo.InvariantCulture) + " passed, "
                + failures.Count.ToString(CultureInfo.InvariantCulture) + " FAILED:");

            for (int i = 0; i < failures.Count; i++)
            {
                Console.WriteLine("  • " + failures[i]);
            }

            return 1;
        }
    }

    public static class Assert
    {
        public static void True(bool condition, string message)
        {
            if (!condition)
            {
                throw new AssertionException("expected true — " + message);
            }
        }

        public static void False(bool condition, string message)
        {
            if (condition)
            {
                throw new AssertionException("expected false — " + message);
            }
        }

        public static void Equal(object expected, object actual, string message)
        {
            if (!Equals(expected, actual))
            {
                throw new AssertionException(
                    message + " — expected <" + Describe(expected) + ">, got <" + Describe(actual) + ">");
            }
        }

        public static void Near(float expected, float actual, float tolerance, string message)
        {
            if (System.Math.Abs(expected - actual) > tolerance)
            {
                throw new AssertionException(
                    message + " — expected " + Format(expected) + " ± " + Format(tolerance)
                    + ", got " + Format(actual));
            }
        }

        public static void Greater(float value, float floor, string message)
        {
            if (value <= floor)
            {
                throw new AssertionException(
                    message + " — expected > " + Format(floor) + ", got " + Format(value));
            }
        }

        public static void Less(float value, float ceiling, string message)
        {
            if (value >= ceiling)
            {
                throw new AssertionException(
                    message + " — expected < " + Format(ceiling) + ", got " + Format(value));
            }
        }

        public static void NotNull(object value, string message)
        {
            if (value == null)
            {
                throw new AssertionException("expected non-null — " + message);
            }
        }

        public static void Null(object value, string message)
        {
            if (value != null)
            {
                throw new AssertionException("expected null — " + message);
            }
        }

        private static string Format(float value)
        {
            return value.ToString("0.####", CultureInfo.InvariantCulture);
        }

        private static string Describe(object value)
        {
            return value == null ? "null" : value.ToString();
        }
    }
}
