using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;

namespace VideoCardDriverReloader
{
    internal class VideoCardDevice
    {
        public string InstanceId { get; set; } = string.Empty;
        public string? FriendlyName { get; set; }
        public string? Description { get; set; }
        public NativeMethods.SP_DEVINFO_DATA DeviceInfoData { get; set; }
    }

    internal static class VideoCardDriverHelper
    {
        /// <summary>
        /// Reloads all video card drivers by disabling and re-enabling them.
        /// </summary>
        /// <returns>Number of video cards successfully reloaded</returns>
        public static int ReloadAllVideoCards()
        {
            var devices = GetAllVideoCardDevices();
            
            if (devices.Count == 0)
            {
                Console.WriteLine("No video cards found on the system.");
                return 0;
            }

            Console.WriteLine($"Found {devices.Count} video card(s).");
            Console.WriteLine();

            int successCount = 0;
            foreach (var device in devices)
            {
                try
                {
                    Console.WriteLine($"Reloading: {device.FriendlyName ?? device.Description ?? device.InstanceId}");
                    ReloadDevice(device);
                    successCount++;
                    Console.WriteLine("  ✓ Successfully reloaded");
                    Console.WriteLine();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"  ✗ Failed to reload: {ex.Message}");
                    Console.WriteLine();
                }
            }

            return successCount;
        }

        /// <summary>
        /// Enumerates all display adapter devices on the system.
        /// </summary>
        /// <returns>List of video card devices</returns>
        public static List<VideoCardDevice> GetAllVideoCardDevices()
        {
            var devices = new List<VideoCardDevice>();
            IntPtr deviceInfoSet = IntPtr.Zero;

            try
            {
                // Get device information set for all display adapters
                Guid displayAdapterGuid = NativeMethods.DisplayAdapterGuid;
                
                // Try with Present flag first (only currently installed devices)
                deviceInfoSet = NativeMethods.SetupDiGetClassDevs(
                    ref displayAdapterGuid,
                    null,
                    IntPtr.Zero,
                    NativeMethods.SetupDiGetClassDevsFlags.Present
                );

                // If that returns invalid handle, try with Default flag
                if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
                {
                    int error1 = Marshal.GetLastWin32Error();
                    
                    // Try without Present flag - get all devices in the class
                    deviceInfoSet = NativeMethods.SetupDiGetClassDevs(
                        ref displayAdapterGuid,
                        null,
                        IntPtr.Zero,
                        NativeMethods.SetupDiGetClassDevsFlags.Default
                    );
                    
                    if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
                    {
                        int error2 = Marshal.GetLastWin32Error();
                        throw new Win32Exception(error2, $"Failed to get device information set. Error (Present): {error1}, Error (Default): {error2}. Make sure you're running as administrator.");
                    }
                }

                // Enumerate devices
                uint memberIndex = 0;
                while (true)
                {
                    var deviceInfoData = new NativeMethods.SP_DEVINFO_DATA
                    {
                        cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_DEVINFO_DATA))
                    };

                    bool success = NativeMethods.SetupDiEnumDeviceInfo(
                        deviceInfoSet,
                        memberIndex,
                        ref deviceInfoData
                    );

                    if (!success)
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == NativeMethods.ERROR_NO_MORE_ITEMS)
                        {
                            // This is expected when we've enumerated all devices
                            break;
                        }
                        throw new Win32Exception(error, $"Failed to enumerate device at index {memberIndex}. Error: {error}");
                    }

                    // Get device information
                    string instanceId = NativeMethods.GetDeviceInstanceId(deviceInfoSet, ref deviceInfoData);
                    string? friendlyName = NativeMethods.GetDeviceRegistryPropertyString(
                        deviceInfoSet,
                        ref deviceInfoData,
                        NativeMethods.SPDRP_FRIENDLYNAME
                    );
                    string? description = NativeMethods.GetDeviceRegistryPropertyString(
                        deviceInfoSet,
                        ref deviceInfoData,
                        NativeMethods.SPDRP_DEVICEDESC
                    );

                    devices.Add(new VideoCardDevice
                    {
                        InstanceId = instanceId,
                        FriendlyName = friendlyName,
                        Description = description,
                        DeviceInfoData = deviceInfoData
                    });

                    memberIndex++;
                }
            }
            finally
            {
                if (deviceInfoSet != IntPtr.Zero && deviceInfoSet != new IntPtr(-1))
                {
                    NativeMethods.SetupDiDestroyDeviceInfoList(deviceInfoSet);
                }
            }

            return devices;
        }

        /// <summary>
        /// Reloads a specific device by disabling and then re-enabling it.
        /// </summary>
        /// <param name="device">The device to reload</param>
        private static void ReloadDevice(VideoCardDevice device)
        {
            IntPtr deviceInfoSet = IntPtr.Zero;

            try
            {
                // Get device information set for the display adapter class
                Guid displayAdapterGuid = NativeMethods.DisplayAdapterGuid;
                deviceInfoSet = NativeMethods.SetupDiGetClassDevs(
                    ref displayAdapterGuid,
                    null,
                    IntPtr.Zero,
                    NativeMethods.SetupDiGetClassDevsFlags.Present
                );

                if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to get device information set");
                }

                // Find the device by instance ID
                var deviceInfoData = FindDeviceByInstanceId(deviceInfoSet, device.InstanceId);
                if (deviceInfoData == null)
                {
                    throw new InvalidOperationException($"Device with instance ID '{device.InstanceId}' not found");
                }

                // Disable the device
                ChangeDeviceState(deviceInfoSet, deviceInfoData.Value, NativeMethods.DiStateChangeAction.Disable);

                // Wait a moment for the device to fully disable
                Thread.Sleep(1000);

                // Enable the device
                ChangeDeviceState(deviceInfoSet, deviceInfoData.Value, NativeMethods.DiStateChangeAction.Enable);
            }
            finally
            {
                if (deviceInfoSet != IntPtr.Zero && deviceInfoSet != new IntPtr(-1))
                {
                    NativeMethods.SetupDiDestroyDeviceInfoList(deviceInfoSet);
                }
            }
        }

        /// <summary>
        /// Finds a device by its instance ID within a device information set.
        /// </summary>
        private static NativeMethods.SP_DEVINFO_DATA? FindDeviceByInstanceId(IntPtr deviceInfoSet, string instanceId)
        {
            uint memberIndex = 0;
            while (true)
            {
                var deviceInfoData = new NativeMethods.SP_DEVINFO_DATA
                {
                    cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_DEVINFO_DATA))
                };

                bool success = NativeMethods.SetupDiEnumDeviceInfo(
                    deviceInfoSet,
                    memberIndex,
                    ref deviceInfoData
                );

                if (!success)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == NativeMethods.ERROR_NO_MORE_ITEMS)
                    {
                        break; // Not found
                    }
                    throw new Win32Exception(error, "Failed to enumerate device while searching");
                }

                string currentInstanceId = NativeMethods.GetDeviceInstanceId(deviceInfoSet, ref deviceInfoData);
                if (string.Equals(currentInstanceId, instanceId, StringComparison.OrdinalIgnoreCase))
                {
                    return deviceInfoData;
                }

                memberIndex++;
            }

            return null;
        }

        /// <summary>
        /// Changes the state of a device (enable/disable).
        /// </summary>
        private static void ChangeDeviceState(
            IntPtr deviceInfoSet,
            NativeMethods.SP_DEVINFO_DATA deviceInfoData,
            NativeMethods.DiStateChangeAction action)
        {
            var classInstallHeader = new NativeMethods.SP_CLASSINSTALL_HEADER
            {
                cbSize = Marshal.SizeOf(typeof(NativeMethods.SP_CLASSINSTALL_HEADER)),
                InstallFunction = NativeMethods.DIF_PROPERTYCHANGE
            };

            var propChangeParams = new NativeMethods.SP_PROPCHANGE_PARAMS
            {
                ClassInstallHeader = classInstallHeader,
                StateChange = action,
                Scope = NativeMethods.DiStateChangeScope.Global,
                HwProfile = 0
            };

            // Set the class install parameters
            bool success = NativeMethods.SetupDiSetClassInstallParams(
                deviceInfoSet,
                ref deviceInfoData,
                ref propChangeParams,
                Marshal.SizeOf(typeof(NativeMethods.SP_PROPCHANGE_PARAMS))
            );

            if (!success)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), $"Failed to set class install parameters for {(action == NativeMethods.DiStateChangeAction.Disable ? "disable" : "enable")}");
            }

            // Call the class installer to perform the state change
            success = NativeMethods.SetupDiCallClassInstaller(
                NativeMethods.DIF_PROPERTYCHANGE,
                deviceInfoSet,
                ref deviceInfoData
            );

            if (!success)
            {
                int error = Marshal.GetLastWin32Error();
                string actionName = action == NativeMethods.DiStateChangeAction.Disable ? "disable" : "enable";
                
                // ERROR_ACCESS_DENIED (5) often means admin rights are needed
                if (error == 5)
                {
                    throw new Win32Exception(error, $"Access denied. Administrator privileges are required to {actionName} the device. The device may also not support software {actionName}.");
                }
                
                throw new Win32Exception(error, $"Failed to {actionName} device. Error: {error}");
            }
        }
    }
}

