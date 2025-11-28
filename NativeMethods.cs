using System;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32.SafeHandles;
using System.ComponentModel;

namespace VideoCardDriverReloader
{
    internal static class NativeMethods
    {
        // Display Adapter GUID: {4d36e968-e325-11ce-bfc1-08002be10318}
        // This is the standard Windows GUID for Display Adapters
        private static readonly Guid _displayAdapterGuid = new Guid("{4d36e968-e325-11ce-bfc1-08002be10318}");
        
        public static Guid DisplayAdapterGuid => _displayAdapterGuid;

        // SetupDiGetClassDevs flags
        [Flags]
        internal enum SetupDiGetClassDevsFlags : uint
        {
            Default = 0x00000001,
            Present = 0x00000002,
            AllClasses = 0x00000004,
            Profile = 0x00000008,
            DeviceInterface = 0x00000010
        }

        // Device state change actions
        internal enum DiStateChangeAction : uint
        {
            Enable = 1,  // DICS_ENABLE
            Disable = 2, // DICS_DISABLE
            PropChange = 3,
            Start = 4,
            Stop = 5
        }

        // Device state change scope
        internal enum DiStateChangeScope : uint
        {
            Global = 0x00000001,        // DICS_FLAG_GLOBAL
            ConfigSpecific = 0x00000002, // DICS_FLAG_CONFIGSPECIFIC
            ConfigGeneral = 0x00000004   // DICS_FLAG_CONFIGGENERAL
        }

        // SP_DEVINFO_DATA structure
        [StructLayout(LayoutKind.Sequential)]
        internal struct SP_DEVINFO_DATA
        {
            public int cbSize;
            public Guid ClassGuid;
            public uint DevInst;
            public IntPtr Reserved;
        }

        // SP_PROPCHANGE_PARAMS structure
        [StructLayout(LayoutKind.Sequential)]
        internal struct SP_PROPCHANGE_PARAMS
        {
            public SP_CLASSINSTALL_HEADER ClassInstallHeader;
            public DiStateChangeAction StateChange;
            public DiStateChangeScope Scope;
            public uint HwProfile;
        }

        // SP_CLASSINSTALL_HEADER structure
        [StructLayout(LayoutKind.Sequential)]
        internal struct SP_CLASSINSTALL_HEADER
        {
            public int cbSize;
            public uint InstallFunction;
        }

        // SetupDiGetClassDevs
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        internal static extern IntPtr SetupDiGetClassDevs(
            ref Guid ClassGuid,
            [MarshalAs(UnmanagedType.LPTStr)] string? Enumerator,
            IntPtr hwndParent,
            SetupDiGetClassDevsFlags Flags
        );

        // SetupDiDestroyDeviceInfoList
        [DllImport("setupapi.dll", SetLastError = true)]
        internal static extern bool SetupDiDestroyDeviceInfoList(IntPtr DeviceInfoSet);

        // SetupDiEnumDeviceInfo
        [DllImport("setupapi.dll", SetLastError = true)]
        internal static extern bool SetupDiEnumDeviceInfo(
            IntPtr DeviceInfoSet,
            uint MemberIndex,
            ref SP_DEVINFO_DATA DeviceInfoData
        );

        // SetupDiGetDeviceInstanceId
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        internal static extern bool SetupDiGetDeviceInstanceId(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            IntPtr DeviceInstanceId,
            int DeviceInstanceIdSize,
            out int RequiredSize
        );

        // SetupDiGetDeviceRegistryProperty
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        internal static extern bool SetupDiGetDeviceRegistryProperty(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            uint Property,
            out uint PropertyRegDataType,
            IntPtr PropertyBuffer,
            int PropertyBufferSize,
            out int RequiredSize
        );

        // SetupDiSetClassInstallParams
        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Auto)]
        internal static extern bool SetupDiSetClassInstallParams(
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData,
            ref SP_PROPCHANGE_PARAMS ClassInstallParams,
            int ClassInstallParamsSize
        );

        // SetupDiCallClassInstaller
        [DllImport("setupapi.dll", SetLastError = true)]
        internal static extern bool SetupDiCallClassInstaller(
            uint InstallFunction,
            IntPtr DeviceInfoSet,
            ref SP_DEVINFO_DATA DeviceInfoData
        );

        // SetupDiGetDeviceRegistryProperty property codes
        internal const uint SPDRP_DEVICEDESC = 0x00000000;
        internal const uint SPDRP_FRIENDLYNAME = 0x0000000C;
        internal const uint SPDRP_HARDWAREID = 0x00000001;

        // DIF function codes
        internal const uint DIF_PROPERTYCHANGE = 0x00000012;

        // Error codes
        internal const int ERROR_NO_MORE_ITEMS = 259;
        internal const int ERROR_INSUFFICIENT_BUFFER = 122;

        // Helper method to get device instance ID as string
        internal static string GetDeviceInstanceId(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData)
        {
            int requiredSize = 0;
            SetupDiGetDeviceInstanceId(deviceInfoSet, ref deviceInfoData, IntPtr.Zero, 0, out requiredSize);

            if (requiredSize == 0)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to get required size for device instance ID");
            }

            IntPtr buffer = Marshal.AllocHGlobal(requiredSize * 2); // Unicode
            try
            {
                if (!SetupDiGetDeviceInstanceId(deviceInfoSet, ref deviceInfoData, buffer, requiredSize * 2, out _))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Failed to get device instance ID");
                }

                return Marshal.PtrToStringAuto(buffer) ?? string.Empty;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        // Helper method to get device registry property as string
        internal static string? GetDeviceRegistryPropertyString(IntPtr deviceInfoSet, ref SP_DEVINFO_DATA deviceInfoData, uint property)
        {
            int requiredSize = 0;
            SetupDiGetDeviceRegistryProperty(
                deviceInfoSet,
                ref deviceInfoData,
                property,
                out _,
                IntPtr.Zero,
                0,
                out requiredSize
            );

            if (requiredSize == 0)
            {
                return null;
            }

            IntPtr buffer = Marshal.AllocHGlobal(requiredSize);
            try
            {
                if (!SetupDiGetDeviceRegistryProperty(
                    deviceInfoSet,
                    ref deviceInfoData,
                    property,
                    out _,
                    buffer,
                    requiredSize,
                    out _))
                {
                    return null;
                }

                return Marshal.PtrToStringAuto(buffer);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
    }
}

