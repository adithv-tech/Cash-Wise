using System;

namespace Islebound.Tests
{
    /// <summary>
    /// Head-less test entry point. Exits non-zero when anything fails, so CI can gate on it.
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            // Box-drawing and em dashes in the output are UTF-8; without this they
            // render as '?' under a non-UTF-8 console default.
            Console.OutputEncoding = new System.Text.UTF8Encoding(false);

            Console.WriteLine("ISLEBOUND — core simulation tests");

            TestRunner runner = new TestRunner();

            WorldTests.Run(runner);
            VitalsTests.Run(runner);
            LocomotionTests.Run(runner);
            InteractionTests.Run(runner);
            FactionTests.Run(runner);
            BuildingTests.Run(runner);
            SerializationTests.Run(runner);

            return runner.Report();
        }
    }
}
