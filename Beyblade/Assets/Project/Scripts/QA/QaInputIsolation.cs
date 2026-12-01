using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;

namespace BeybladeCombat
{
    // Only constructed by the explicit standalone QA driver. It does not alter
    // global InputSettings, production input routing, or normal player controls.
    internal sealed class QaInputIsolation : IDisposable
    {
        readonly InputDevice retained;
        readonly Action<InputDevice> report;
        readonly Func<InputDevice, bool> scope;
        readonly HashSet<InputDevice> disabledByUs = new HashSet<InputDevice>();
        bool disposed;

        public QaInputIsolation(InputDevice retained, Action<InputDevice> report, Func<InputDevice, bool> scope = null)
        {
            this.retained = retained ?? throw new ArgumentNullException(nameof(retained));
            this.report = report;
            this.scope = scope;
            InputSystem.onDeviceChange += OnDeviceChange;
            try
            {
                foreach (var device in InputSystem.devices.ToArray()) Isolate(device);
            }
            catch { Dispose(); throw; }
        }

        public bool IsIsolated => retained.added && retained.enabled &&
            InputSystem.devices.All(d => !Eligible(d) || !d.enabled);

        bool Eligible(InputDevice device) => device != retained &&
            (scope == null || scope(device)) &&
            (device is Keyboard || device is Pointer || device is Gamepad || device is Joystick);

        void Isolate(InputDevice device)
        {
            if (disposed || !Eligible(device) || !device.added || !device.enabled) return;
            // Track before disabling so exceptional setup still has a restore record.
            disabledByUs.Add(device);
            InputSystem.DisableDevice(device);
            report?.Invoke(device);
        }

        void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected || change == InputDeviceChange.Enabled)
                Isolate(device);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            InputSystem.onDeviceChange -= OnDeviceChange;
            var errors = new List<Exception>();
            foreach (var device in disabledByUs)
                if (device.added && !device.enabled)
                    try { InputSystem.EnableDevice(device); }
                    catch (Exception ex) { errors.Add(ex); }
            disabledByUs.Clear();
            if (errors.Count != 0) throw new AggregateException("QA input restoration failed", errors);
        }
    }
}
