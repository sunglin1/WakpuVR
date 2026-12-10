using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Readers;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;
using InputDevice = UnityEngine.InputSystem.InputDevice;

namespace WakpuVR
{
    [DefaultExecutionOrder(-10000)]
    public sealed class GroundedKeyboardLocomotion : MonoBehaviour, IXRInputValueReader<Vector2>
    {
        [SerializeField] private GameObject desktopSimulation;
        [SerializeField] private bool enableDesktopControls = true;
        private readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();
        private XRInputValueReader<Vector2> moveReader;
        private XRInteractionSimulator simulator;
        private IXRInputValueReader<Vector2> previousBypass;
        private XRInputValueReader.InputSourceMode previousX, previousY, previousZ;
        private Vector2 keyboardMove;
        private bool desktopActive;
        private bool initialized;
        private bool hardwareDetected;

        private void OnEnable()
        {
            InputSystem.onDeviceChange += OnDeviceChange;
            RefreshInputMode();
        }

        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (device is XRHMD) RefreshInputMode();
        }

        private void RefreshInputMode()
        {
            // Stay in hardware mode through brief tracking/focus loss; never replace a live VR session with simulation.
            hardwareDetected |= HasHeadset();
            bool useDesktop = Application.isEditor && enableDesktopControls && !hardwareDetected;
            if (initialized && desktopActive == useDesktop)
            {
                if (desktopSimulation != null && desktopSimulation.activeSelf != useDesktop)
                    desktopSimulation.SetActive(useDesktop);
                if (desktopActive && moveReader == null) BindKeyboard();
                return;
            }
            initialized = true;
            desktopActive = useDesktop;
            ReleaseKeyboard();
            // Disable the entire group, including its simulated device lifecycle manager.
            // This runs before the simulator's Awake, so hardware input is never replaced on startup.
            if (desktopSimulation != null) desktopSimulation.SetActive(useDesktop);
            if (useDesktop) BindKeyboard();
        }

        private void BindKeyboard()
        {
            if (moveReader != null || desktopSimulation == null || !desktopSimulation.activeInHierarchy) return;
            var move = FindFirstObjectByType<DynamicMoveProvider>();
            simulator = desktopSimulation.GetComponent<XRInteractionSimulator>();
            if (move == null || simulator == null || !simulator.isActiveAndEnabled) return;
            moveReader = move.leftHandMoveInput;
            previousBypass = moveReader.bypass;
            moveReader.bypass = this;
            previousX = simulator.translateXInput.inputSourceMode;
            previousY = simulator.translateYInput.inputSourceMode;
            previousZ = simulator.translateZInput.inputSourceMode;
            simulator.translateXInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            simulator.translateYInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
            simulator.translateZInput.inputSourceMode = XRInputValueReader.InputSourceMode.Unused;
        }

        private bool HasHeadset()
        {
            SubsystemManager.GetSubsystems(displays);
            foreach (var display in displays)
                if (display.running) return true;
            // Native HMD discovery can precede the display starting. Simulated HMDs must not disable themselves.
            foreach (var device in InputSystem.devices)
                if (device is XRHMD && device.native) return true;
            return false;
        }

        private void Update()
        {
            RefreshInputMode();
            if (!desktopActive || moveReader == null) return;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !Application.isFocused) { keyboardMove = Vector2.zero; return; }
            keyboardMove = Vector2.ClampMagnitude(new Vector2(
                (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f),
                (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f)), 1f);
        }

        public Vector2 ReadValue()
        {
            Vector2 original = previousBypass != null ? previousBypass.ReadValue() : moveReader.ReadValue();
            return Vector2.ClampMagnitude(original + keyboardMove, 1f);
        }

        public bool TryReadValue(out Vector2 value)
        {
            bool read = previousBypass != null ? previousBypass.TryReadValue(out value) : moveReader.TryReadValue(out value);
            value = Vector2.ClampMagnitude(value + keyboardMove, 1f);
            return read || keyboardMove != Vector2.zero;
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;
            ReleaseKeyboard();
            desktopActive = false;
            initialized = false;
            if (desktopSimulation != null) desktopSimulation.SetActive(false);
        }

        private void ReleaseKeyboard()
        {
            keyboardMove = Vector2.zero;
            if (moveReader == null) return;
            if (ReferenceEquals(moveReader.bypass, this)) moveReader.bypass = previousBypass;
            if (simulator != null)
            {
                simulator.translateXInput.inputSourceMode = previousX;
                simulator.translateYInput.inputSourceMode = previousY;
                simulator.translateZInput.inputSourceMode = previousZ;
            }
            moveReader = null;
        }
    }
}
