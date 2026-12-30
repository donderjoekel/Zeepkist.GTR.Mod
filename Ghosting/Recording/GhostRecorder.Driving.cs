using Rewired;
using TNRD.Zeepkist.GTR.Ghosting.Recording.Data;

namespace TNRD.Zeepkist.GTR.Ghosting.Recording;

public partial class GhostRecorder
{
    private DrivingDevice? _devices;

    private void StartDrivingCapture()
    {
        _devices = DrivingDevice.None;
        SampleDriving(_setupCar.cc);
    }

    private static int CameraType(New_ControlCar car) =>
        car.cameraManager == null ? -1 : car.cameraManager.isFirstPerson ? 1 : 0;

    private void SampleDriving(New_ControlCar car)
    {
        if (_finishCaptured || !_devices.HasValue) return;
        if (car == null) { _devices = null; return; }
        if (GetRagdollState(car)) return;
        if (car.SteerAction2 == null || car.BrakeAction2 == null || car.ArmsUpAction2 == null)
        {
            _devices = null;
            return;
        }
        // Follow the game's binding fallbacks when the paraglider opens.
        Observe(car.GetSteerBasedOnCurrentState());
        Observe(car.GetDownBasedOnCurrentState());
        Observe(car.GetUpBasedOnCurrentState());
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
            _devices |= controller.type switch
            {
                ControllerType.Keyboard => DrivingDevice.Keyboard,
                ControllerType.Joystick when controller.ImplementsTemplate<IRacingWheelTemplate>() => DrivingDevice.SteeringWheel,
                ControllerType.Joystick when controller.ImplementsTemplate<IGamepadTemplate>() => DrivingDevice.Controller,
                _ => DrivingDevice.Other
            };
        }
    }
}
