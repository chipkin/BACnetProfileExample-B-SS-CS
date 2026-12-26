// SPDX-License-Identifier: CC0-1.0
// Public-domain example code (CC0) - see ../LICENSE.

// CASExampleHelper.cs
// =============================================================================
// Shared plumbing for the C# BACnet examples: the command line, the version
// banner and the interactive keys. None of it is BACnet - the UDP socket, the
// callbacks and the I-Am that this file carried up to version 1.2.0 are inside
// the Chipkin.CASBACnetStack package now.
// =============================================================================

using System;
using Chipkin.BACnet;

namespace CASBACnetStackExample
{
    public static class CASExampleHelper
    {
        public const string COMMON_VERSION = "2.0.0";

        /// <summary>The example's, the stack's and this helper's version - so a bug report always says which builds were running.</summary>
        public static void PrintVersion(string appName, string appVersion)
        {
            Console.WriteLine(appName + " v" + appVersion);
            Console.WriteLine("CAS BACnet Stack version: " + typeof(Device).Assembly.GetName().Version.ToString(3));
            Console.WriteLine("Common helper (common/) version: " + COMMON_VERSION);
        }

        /// <summary>The interactive key list (the 'h' key and --help both print it).</summary>
        public static void PrintInteractiveCommands()
        {
            Console.WriteLine("Commands:");
            Console.WriteLine("  h     - show this help (version + commands)");
            Console.WriteLine("  q     - quit");
            Console.WriteLine("  up    - increase Analog Input 1 by 1.1");
            Console.WriteLine("  down  - decrease Analog Input 1 by 1.1");
        }

        /// <summary>The 'h' key: version banner, then the key list.</summary>
        public static void PrintHelp(string appName, string appVersion)
        {
            PrintVersion(appName, appVersion);
            PrintInteractiveCommands();
        }

        // ---------------------------------------------------------------------
        // Interactive keys
        // ---------------------------------------------------------------------

        public enum KeyCommand { None, Help, Quit, ArrowUp, ArrowDown }

        // Keys typed on a redirected stdin (a pipe - how the Wire Tests' harness
        // stops an example, by writing 'q'). Read on a background thread, because
        // a pipe has no non-blocking "is a key waiting" check; the main loop only
        // ever reads this queue. A real console uses Console.KeyAvailable instead.
        private static readonly System.Collections.Concurrent.ConcurrentQueue<KeyCommand> pipedKeys =
            new System.Collections.Concurrent.ConcurrentQueue<KeyCommand>();
        private static System.Threading.Thread pipedKeyReader;

        /// <summary>
        /// The key pressed since the last call, or KeyCommand.None - never blocks.
        /// Keys: h, q, up/down arrows. On a
        /// redirected stdin only the letter keys exist (a pipe carries no arrows).
        /// </summary>
        public static KeyCommand PollKey()
        {
            if (!Console.IsInputRedirected)
            {
                if (!Console.KeyAvailable)
                {
                    return KeyCommand.None;
                }
                ConsoleKeyInfo key = Console.ReadKey(true);
                switch (key.Key)
                {
                    case ConsoleKey.H: return KeyCommand.Help;
                    case ConsoleKey.Q: return KeyCommand.Quit;
                    case ConsoleKey.UpArrow: return KeyCommand.ArrowUp;
                    case ConsoleKey.DownArrow: return KeyCommand.ArrowDown;
                    default: return KeyCommand.None;
                }
            }
            if (pipedKeyReader == null)
            {
                pipedKeyReader = new System.Threading.Thread(() =>
                {
                    int character;
                    while ((character = Console.In.Read()) >= 0)
                    {
                        if (character == 'q' || character == 'Q')
                        {
                            pipedKeys.Enqueue(KeyCommand.Quit);
                        }
                        else if (character == 'h' || character == 'H')
                        {
                            pipedKeys.Enqueue(KeyCommand.Help);
                        }
                    }
                });
                pipedKeyReader.IsBackground = true; // never keeps the process alive on exit
                pipedKeyReader.Start();
            }
            return pipedKeys.TryDequeue(out KeyCommand pipedKey) ? pipedKey : KeyCommand.None;
        }

        /// <summary>Prints help/version and returns true if the caller should exit.</summary>
        /// <param name="showDeviceNameCliOption">true when the example reads --deviceName with
        /// ParseDeviceNameArg() below, so the help lists it (added common/ 1.2.0; the default,
        /// false, prints exactly what 1.1.0 printed).</param>
        public static bool HandleHelpAndVersionArgs(string[] args, string appName, string appVersion,
                                                    bool showDeviceNameCliOption = false)
        {
            foreach (string arg in args)
            {
                if (arg == "--help" || arg == "-h")
                {
                    PrintVersion(appName, appVersion);
                    Console.WriteLine();
                    Console.WriteLine("Options:");
                    Console.WriteLine("  --help              Show this help and exit");
                    Console.WriteLine("  --version           Show version information and exit");
                    Console.WriteLine("  --deviceID <inst>   BACnet Device instance (0..4194302)");
                    if (showDeviceNameCliOption)
                    {
                        Console.WriteLine("  --deviceName <text> The Device object's Object_Name (1.." + MAX_DEVICE_NAME_LENGTH +
                                          " bytes,");
                        Console.WriteLine("                      no control characters). It must be unique across the");
                        Console.WriteLine("                      BACnet internetwork, so give every unit its own.");
                        Console.WriteLine("                      Default: this example's own name.");
                    }
                    Console.WriteLine("  --port <udp>        BACnet/IP UDP port (default 47808)");
                    Console.WriteLine("  --address <ip>      The IPv4 address of this computer to use. Needed when it has");
                    Console.WriteLine("                      several networks; 127.0.0.1 keeps all traffic on this");
                    Console.WriteLine("                      computer. Default: the address of the default route.");
                    Console.WriteLine("  --dcc-password <text>");
                    Console.WriteLine("                      The password (1..20 characters) that a management station");
                    Console.WriteLine("                      must send to silence or restart this device. It crosses the");
                    Console.WriteLine("                      network in plaintext: a guard against accidents, not security.");
                    Console.WriteLine();
                    PrintInteractiveCommands();
                    return true;
                }
            }
            foreach (string arg in args)
            {
                if (arg == "--version")
                {
                    PrintVersion(appName, appVersion);
                    return true;
                }
            }
            return false;
        }

        /// <summary>The text after the option (--address, --dcc-password), or the fallback.</summary>
        public static string ParseTextArg(string[] args, string name, string fallback)
        {
            int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
        }

        private static int ParseNumberArg(string[] args, string name, int min, int max, int fallback)
        {
            int index = Array.IndexOf(args, name);
            if (index < 0)
            {
                return fallback;
            }
            string raw = (index + 1) < args.Length ? args[index + 1] : null;
            int value = 0;
            if (raw == null || !int.TryParse(raw, out value) || value < min || value > max)
            {
                Console.Error.WriteLine("Error: " + name + " expects an integer " + min + ".." + max +
                    ", got \"" + (raw ?? "") + "\".");
                Environment.Exit(1);
            }
            return value;
        }

        public static ushort ParsePortArg(string[] args, ushort fallback)
        {
            return (ushort)ParseNumberArg(args, "--port", 1, 65535, fallback);
        }

        public static uint ParseDeviceIdArg(string[] args, uint fallback)
        {
            // 4194303 is the BACnet "unconfigured" sentinel - a real device may not use it.
            return (uint)ParseNumberArg(args, "--deviceID", 0, 4194302, (int)fallback);
        }

        /// <summary>The longest Device Object_Name --deviceName accepts, in UTF-8 bytes.</summary>
        public const int MAX_DEVICE_NAME_LENGTH = 255;

        /// <summary>
        /// The Device object's Object_Name to use: the value after "--deviceName" if present
        /// and valid, else defaultDeviceName. Object_Name must be unique across the BACnet
        /// internetwork (cl. 12.1.1.4 / 12.11), so two units that share a compile-time name are
        /// non-conformant the moment both are installed; this makes it per-unit configurable at
        /// start-up, the same way --deviceID makes the instance configurable. Valid = 1..
        /// MAX_DEVICE_NAME_LENGTH bytes of UTF-8 and no control characters (a name must be
        /// printable); anything else prints a warning and keeps the default. The same rules as
        /// the C++ edition's ParseDeviceNameArg(). Added common/ 1.2.0.
        /// </summary>
        public static string ParseDeviceNameArg(string[] args, string defaultDeviceName)
        {
            for (int i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] != "--deviceName")
                {
                    continue;
                }
                string name = args[i + 1];
                int length = System.Text.Encoding.UTF8.GetByteCount(name);
                bool printable = length > 0 && length <= MAX_DEVICE_NAME_LENGTH;
                foreach (char character in name)
                {
                    if (character < 0x20 || character == 0x7F)
                    {
                        printable = false;
                    }
                }
                if (printable)
                {
                    return name;
                }
                Console.WriteLine("Warning: ignoring invalid --deviceName (want 1.." + MAX_DEVICE_NAME_LENGTH +
                    " bytes, no control characters); using \"" + defaultDeviceName + "\".");
            }
            return defaultDeviceName;
        }
    }
}
