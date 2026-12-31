using Rewired;
using TNRD.Zeepkist.GTR.Ghosting.Recording.Data;

namespace TNRD.Zeepkist.GTR.Ghosting.Recording;

public partial class GhostRecorder
{
    private DrivingDevice? _devices;
    private DrivingDevice _heldDevices;
    private DrivingDevice _pressedDevices;

    private void StartDrivingCapture()
    {
        _devices = DrivingDevice.None;
        _heldDevices = _pressedDevices = DrivingDevice.None;
        SampleDriving(_setupCar.cc);
    }

    // Retain taps between physics frames, but never carry a released device into later frames.
    private int? TakeFrameDevices()
    {
        var active = _heldDevices | _pressedDevices;
        _pressedDevices = DrivingDevice.None;
        return _devices.HasValue && active != DrivingDevice.None ? (int?)active : null;
    }

    private static int CameraType(New_ControlCar car) =>
        car.cameraManager == null ? -1 : car.cameraManager.isFirstPerson ? 1 : 0;

    private void SampleDriving(New_ControlCar car)
    {
        if (_finishCaptured || !_devices.HasValue) return;
        var previous = _heldDevices;
        _heldDevices = DrivingDevice.None;
        if (car == null) { _devices = null; return; }
        if (GetRagdollState(car)) return;
        if (car.SteerAction2 == null || car.BrakeAction2 == null || car.ArmsUpAction2 == null)
        {
            _devices = null;
            return;
        }
        Observe(car.GetSteerBasedOnCurrentState());
        Observe(car.GetDownBasedOnCurrentState());
        Observe(car.GetUpBasedOnCurrentState());

        // Only count physical input, not scripted honking from HornTrigger.OnTriggerEnter blocks
        Observe(car.Horn);

        if (car.currentZeepkistState == 3 && car.IsAnalogPitching())
            Observe(car.PitchAnalogAction);

        ObserveLimit(car.SteerLimit10);
        ObserveLimit(car.SteerLimit20);
        ObserveLimit(car.SteerLimit30);
        ObserveLimit(car.SteerLimit40);
        ObserveLimit(car.SteerLimit50);
        ObserveLimit(car.SteerLimit60);
        ObserveLimit(car.SteerLimit70);
        ObserveLimit(car.SteerLimit80);
        ObserveLimit(car.SteerLimit90);
        ObserveLimit(car.SteerLimit100);
        _pressedDevices |= _heldDevices & ~previous;
        _devices |= _heldDevices;
    }

    private void ObserveLimit(InputActionScriptableObject action)
    {
        if (action != null && action.buttonHeld) Observe(action);
    }

    private void Observe(InputActionScriptableObject action)
    {
        if (action == null) return;
        var owner = action.Player ?? InputPlayerScriptableObject.currentPlayer;
        var player = owner?.player;
        if (player == null) { _devices = null; return; }
        var sources = player.GetCurrentInputSources(action.ID);
        if (sources == null) return;
        for (int i = 0; i < sources.Count; i++)
        {
            var controller = sources[i].controller;
            if (controller == null) { _devices = null; return; }
            _heldDevices |= controller.type switch
            {
                ControllerType.Keyboard => DrivingDevice.Keyboard,
                ControllerType.Joystick when controller.ImplementsTemplate<IRacingWheelTemplate>() => DrivingDevice.SteeringWheel,
                ControllerType.Joystick when controller.ImplementsTemplate<IGamepadTemplate>() => DrivingDevice.Controller,
                _ => DrivingDevice.Other
            };
        }
    }
}
