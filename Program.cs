// SPDX-License-Identifier: CC0-1.0
// Public-domain example code (CC0) - see LICENSE. The CAS BACnet Stack itself is
// a separate, commercially licensed product and is not covered by CC0.
// =============================================================================
// BACnet Profile Example - B-SS (BACnet Smart Sensor) - C#
//
// This example shows the *minimum* needed to implement the BACnet "B-SS"
// (Smart Sensor) device profile with the CAS BACnet Stack for .NET, the
// package `Chipkin.CASBACnetStack`.
//
// A B-SS is a simple sensing device (ANSI/ASHRAE 135-2024, Annex L.4.5). A client
// reads the sensor and gets what it is measuring NOW. Its only mandatory service:
//
//     DS-RP-B  - respond to ReadProperty requests
//
// plus the ability to be discovered: it answers Who-Is with I-Am and announces
// itself with an I-Am on start-up. The package does both by itself.
//
// ONE EXTRA, NOT REQUIRED BY B-SS. The example also executes
// DeviceCommunicationControl (DM-DCC-B): a management station can tell it to stop
// and resume initiating messages.
//
// The device:
//
//     Device 389001          "Chipkin Example B-SS"
//     Analog Input  1        "Bronze"     (degrees Celsius; ramps 18.0 .. 26.0)
//     Binary Input  1        "Emerald"    (active / inactive; toggles every 3 s)
//     Multi-State Input 1    "Hot Pink"   (On / Off / Auto; steps every 4 s)
//     Network Port 1         "Vermilion"  (the BACnet/IP port - every device has one)
//
// Each object has a colour name, a convention shared across this example series.
//
// WHAT THE PACKAGE DOES FOR YOU. `Device` opens the UDP port, runs the stack on a
// thread of its own, and serves every property BACnet requires of each object. This
// file only says what the device IS (sections 1 and 3) and what it MEASURES
// (section 2). Set `point.Value` from any thread, whenever your data changes.
//
// Keys: h = help, q = quit, up/down = change the Analog Input by +/-1.1.
// Options: dotnet run -c Release -- --help
// =============================================================================
using System;
using System.Diagnostics;
using System.IO;
using CASBACnetStackExample;
using Chipkin.BACnet;
using Stack = CASBACnetStack.CASBACnetStackAdapter;

namespace BACnetProfileExampleBSSCS
{
    internal static class Program
    {
        // -----------------------------------------------------------------------------
        // 1. Configuration: CHANGE ALL OF THIS BEFORE YOU SHIP
        //
        // Clients read everything in this block, and every discovery tool shows it to the
        // operator. Left as it is, your product announces itself as a Chipkin demo.
        // The full checklist for a new device:
        //   https://bacnetstack.com/documentation/getting-started/new-device-checklist/
        // -----------------------------------------------------------------------------
        private const string APP_NAME = "BACnet B-SS (Smart Sensor) Example - C#";
        private const string APP_VERSION = "2.0.0";

        // The device instance and name must both be unique on the whole BACnet internetwork,
        // so they must be configurable per unit: here with --deviceID and --deviceName.
        private const uint DEVICE_INSTANCE = 389001;
        private const string DEVICE_NAME = "Chipkin Example B-SS";

        // Your BACnet Vendor Identifier. 389 is Chipkin's: request your own (free) at
        // https://bacnet.org/assigned-vendor-ids/ and change VENDOR_NAME to match it.
        private const ushort VENDOR_IDENTIFIER = 389;
        private const string VENDOR_NAME = "Chipkin Automation Systems";
        private const string MODEL_NAME = "CAS BACnet Stack Example - B-SS";
        private const string DEVICE_DESCRIPTION =
            "Chipkin CAS BACnet Stack example - B-SS (Smart Sensor) profile. " +
            "Demonstrates DS-RP-B: ReadProperty plus Who-Is/I-Am with read-only sensor objects.";

        // What a management station must send with DeviceCommunicationControl. Everyone can read
        // this default here, so give every unit its own with --dcc-password.
        private const string DEFAULT_DCC_PASSWORD = "example";

        private static readonly string[] STATES = { "On", "Off", "Auto" };

        // -----------------------------------------------------------------------------
        // 2. The sensor simulation (not BACnet code)
        //
        // This example has no real sensor. ON REAL HARDWARE, replace this class: sample
        // your sensor on a timer, and set the points' values as Step() does.
        //
        // The simulated sensor can also break. While the file named by the environment
        // variable CAS_EXAMPLE_TEST_SENSOR_FAULT_FILE exists, the sensor's wire counts as
        // broken; tests/failure_modes_test.py uses it. Nothing on the network can do it.
        // -----------------------------------------------------------------------------
        private sealed class SensorSimulation
        {
            private readonly string faultFile = Environment.GetEnvironmentVariable("CAS_EXAMPLE_TEST_SENSOR_FAULT_FILE");
            private readonly AnalogPoint temperature;
            private readonly BinaryPoint contact;
            private readonly MultiStatePoint mode;
            private int seconds;
            private double direction = 0.5;

            public SensorSimulation(AnalogPoint temperature, BinaryPoint contact, MultiStatePoint mode)
            {
                this.temperature = temperature;
                this.contact = contact;
                this.mode = mode;
            }

            /// <summary>Called once a second.</summary>
            public void Step()
            {
                seconds++;
                bool broken = File.Exists(faultFile);
                if (broken != (temperature.Reliability != Reliability.NoFaultDetected))
                    Console.WriteLine($"Simulation: Analog Input 1 (Bronze) sensor wire {(broken ? "broken" : "repaired")}");
                double reading = temperature.Value;
                if (broken)
                {
                    // A broken sensor measures nothing new: keep the last good value, and say why it
                    // cannot be trusted. Status_Flags then shows FAULT by itself.
                    temperature.Update(reading, Reliability.OpenLoop);
                }
                else
                {
                    if (reading >= 26.0)
                        direction = -0.5;
                    else if (reading <= 18.0)
                        direction = 0.5;
                    temperature.Update(reading + direction);
                }
                if (seconds % 3 == 0)
                    contact.Value = !contact.Value;
                if (seconds % 4 == 0)
                    mode.Value = mode.Value % STATES.Length + 1;
            }
        }

        // -----------------------------------------------------------------------------
        // 3. The device: what it does not need. Its objects are added in Main().
        // -----------------------------------------------------------------------------
        /// <summary>
        /// Switches off what a B-SS does not need. Device also executes WriteProperty, ReadPropertyMultiple,
        /// WritePropertyMultiple and SubscribeCOV.
        /// A product may well keep them: a profile is a minimum. This example is about the profile.
        /// Stack is the whole CAS BACnet Stack, function by function; OnStackThread calls it.
        /// </summary>
        private static void KeepToTheProfile(Device device)
        {
            const uint confirmedCov = 1, subscribeCov = 5, readMultiple = 14, write = 15, writeMultiple = 16, unconfirmedCov = 28, subscribeProperty = 38;
            uint[] services = { confirmedCov, subscribeCov, readMultiple, write, writeMultiple, unconfirmedCov, subscribeProperty };
            foreach (uint service in services)
                device.OnStackThread(() => Stack.BACnetStack_SetServiceEnabled(device.Instance, service, false));
        }

        // -----------------------------------------------------------------------------
        // 4. Main(): read the options, create the device, then keep the simulation going
        // -----------------------------------------------------------------------------
        private static int Main(string[] args)
        {
            if (CASExampleHelper.HandleHelpAndVersionArgs(args, APP_NAME, APP_VERSION, showDeviceNameCliOption: true))
                return 0;
            CASExampleHelper.PrintVersion(APP_NAME, APP_VERSION);

            uint instance = CASExampleHelper.ParseDeviceIdArg(args, DEVICE_INSTANCE);
            string name = CASExampleHelper.ParseDeviceNameArg(args, DEVICE_NAME);
            var options = new DeviceOptions
            {
                VendorName = VENDOR_NAME,
                ModelName = MODEL_NAME,
                Description = DEVICE_DESCRIPTION,
                SoftwareVersion = APP_VERSION,
                Address = CASExampleHelper.ParseTextArg(args, "--address", null),
                Port = CASExampleHelper.ParsePortArg(args, 47808),
                Password = CASExampleHelper.ParseTextArg(args, "--dcc-password", DEFAULT_DCC_PASSWORD)
            };
            if (options.Password == DEFAULT_DCC_PASSWORD)
                Console.WriteLine("Warning: the password is the example's default, which everyone can read. Set your own with --dcc-password.");
            Console.WriteLine("FYI: DeviceCommunicationControl requires a password (--dcc-password).");

            try
            {
                using var device = new Device(instance, name, VENDOR_IDENTIFIER, options); // leaves the network at the end, whatever happens
                KeepToTheProfile(device);
                AnalogPoint temperature = device.AddAnalogInput(1, "Bronze", EngineeringUnits.DegreesCelsius, 21.5);
                BinaryPoint contact = device.AddBinaryInput(1, "Emerald");
                MultiStatePoint mode = device.AddMultiStateInput(1, "Hot Pink", STATES);
                device.Serve((ObjectType.NetworkPort, 1), PropertyIdentifier.ObjectName, "Vermilion"); // the object is there already
                var simulation = new SensorSimulation(temperature, contact, mode);
                Console.WriteLine($"Device {device.Instance} (\"{device.Name}\") ready on {device.Address}. Press h for help, q to quit.");

                // The device answers clients on its own thread. This loop is the application.
                var clock = Stopwatch.StartNew();
                double nextStep = 1;
                while (device.Wait(TimeSpan.FromSeconds(0.2))) // false: Ctrl+C
                {
                    if (clock.Elapsed.TotalSeconds >= nextStep)
                    {
                        nextStep++;
                        simulation.Step();
                    }
                    CASExampleHelper.KeyCommand key = CASExampleHelper.PollKey();
                    if (key == CASExampleHelper.KeyCommand.Quit)
                        break;
                    if (key == CASExampleHelper.KeyCommand.Help)
                        CASExampleHelper.PrintHelp(APP_NAME, APP_VERSION);
                    else if (key == CASExampleHelper.KeyCommand.ArrowUp || key == CASExampleHelper.KeyCommand.ArrowDown)
                    {
                        temperature.Value += key == CASExampleHelper.KeyCommand.ArrowUp ? 1.1 : -1.1;
                        Console.WriteLine($"Analog Input 1 (Bronze) = {temperature.Value:0.0}");
                    }
                }
            }
            catch (Exception error) when (error is TransportException || error is ArgumentException)
            {
                Console.Error.WriteLine("Error: " + error.Message); // the port is in use, or an option is wrong; the text says which
                return 1;
            }
            Console.WriteLine("Goodbye.");
            return 0;
        }
    }
}
