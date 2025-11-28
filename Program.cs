using System;
using System.Runtime.Versioning;
using System.Security.Principal;

namespace VideoCardDriverReloader
{
    [SupportedOSPlatform("windows")]
    internal class Program
    {
        static int Main(string[] args)
        {
            Console.WriteLine("Video Card Driver Reloader");
            Console.WriteLine("==========================");
            Console.WriteLine();

            // Check for administrator privileges
            if (!IsRunningAsAdministrator())
            {
                Console.WriteLine("ERROR: This application must be run with administrator privileges.");
                Console.WriteLine("Please right-click and select 'Run as administrator'.");
                Console.WriteLine();
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return 1;
            }

            try
            {
                Console.WriteLine("Searching for video cards...");
                Console.WriteLine();

                int reloadedCount = VideoCardDriverHelper.ReloadAllVideoCards();

                Console.WriteLine("==========================");
                Console.WriteLine($"Reloaded {reloadedCount} video card(s) successfully.");
                Console.WriteLine();
                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();

                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine();
                Console.WriteLine("ERROR: An unexpected error occurred:");
                Console.WriteLine(ex.Message);
                Console.WriteLine();
                
                if (ex.InnerException != null)
                {
                    Console.WriteLine("Inner exception:");
                    Console.WriteLine(ex.InnerException.Message);
                    Console.WriteLine();
                }

                Console.WriteLine("Press any key to exit...");
                Console.ReadKey();
                return 1;
            }
        }

        /// <summary>
        /// Checks if the current process is running with administrator privileges.
        /// </summary>
        private static bool IsRunningAsAdministrator()
        {
            try
            {
                WindowsIdentity identity = WindowsIdentity.GetCurrent();
                WindowsPrincipal principal = new WindowsPrincipal(identity);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }
    }
}
