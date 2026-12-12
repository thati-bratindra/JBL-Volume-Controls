using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace JblVolumeControls
{
    /// <summary>An active output device. Whoever receives one must call AudioDevices.Release(Device) when done.</summary>
    sealed class OutputDevice
    {
        public string Name;
        public IMMDevice Device;
    }

    /// <summary>Helpers for finding output devices and getting their volume controls.</summary>
    static class AudioDevices
    {
        public const uint StateActive = 1;              // DEVICE_STATE_ACTIVE
        public const int SessionStateExpired = 2;       // AudioSessionStateExpired

        public static readonly Guid EndpointVolumeId = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
        public static readonly Guid SessionManagerId = new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F");

        const int OutputFlow = 0;                       // eRender
        const uint AnyContext = 23;                     // CLSCTX_ALL
        const uint ReadOnly = 0;                        // STGM_READ
        const ushort StringType = 31;                   // VT_LPWSTR
        static readonly PropertyKey FriendlyNameKey =
            new PropertyKey(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);

        [DllImport("ole32.dll")]
        static extern int PropVariantClear(ref PropVariant value);

        public static IMMDeviceEnumerator CreateEnumerator()
        {
            return (IMMDeviceEnumerator)new MMDeviceEnumeratorClass();
        }

        /// <summary>All active output devices. The caller must release every Device in the list.</summary>
        public static List<OutputDevice> ListActiveOutputs(IMMDeviceEnumerator enumerator)
        {
            var outputs = new List<OutputDevice>();
            IMMDeviceCollection collection;
            enumerator.EnumAudioEndpoints(OutputFlow, StateActive, out collection);
            try
            {
                uint count;
                collection.GetCount(out count);
                for (uint i = 0; i < count; i++)
                {
                    IMMDevice device;
                    collection.Item(i, out device);
                    outputs.Add(new OutputDevice { Name = GetName(device), Device = device });
                }
            }
            finally { Release(collection); }
            return outputs;
        }

        /// <summary>
        /// The active output whose name matches (ignoring upper/lower case), or failing that the first
        /// whose name contains it. Returns null when there is none.
        /// </summary>
        public static OutputDevice FindOutput(IMMDeviceEnumerator enumerator, string name)
        {
            List<OutputDevice> outputs = ListActiveOutputs(enumerator);

            OutputDevice match =
                outputs.Find(o => string.Equals(o.Name, name, StringComparison.OrdinalIgnoreCase)) ??
                outputs.Find(o => name.Length > 0 && o.Name.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);

            foreach (OutputDevice other in outputs)
            {
                if (other != match) Release(other.Device);
            }
            return match;
        }

        /// <summary>The device's name as shown in Sound settings, or "" if it can't be read.</summary>
        public static string GetName(IMMDevice device)
        {
            IPropertyStore properties = null;
            try
            {
                device.OpenPropertyStore(ReadOnly, out properties);
                PropertyKey key = FriendlyNameKey;
                PropVariant value;
                properties.GetValue(ref key, out value);
                try { return value.ValueType == StringType ? Marshal.PtrToStringUni(value.Value) : ""; }
                finally { PropVariantClear(ref value); }
            }
            catch (COMException) { return ""; }
            finally { Release(properties); }
        }

        /// <summary>Gets one of the device's control interfaces, e.g. its volume slider.</summary>
        public static T Activate<T>(IMMDevice device, Guid interfaceId) where T : class
        {
            object instance;
            device.Activate(ref interfaceId, AnyContext, IntPtr.Zero, out instance);
            return (T)instance;
        }

        /// <summary>Frees a COM object now instead of waiting for garbage collection. Safe to call with null.</summary>
        public static void Release(object comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                try { Marshal.ReleaseComObject(comObject); } catch { }
            }
        }
    }
}
