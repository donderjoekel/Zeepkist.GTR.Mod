using TNRD.Zeepkist.GTR.Ghosting.Recording.Data;
using Xunit;

// Exercise recorder state independently of Unity, Harmony scheduling and hardware.
namespace Rewired
{
    public enum ControllerType { Keyboard, Joystick, Mouse }
    public interface IRacingWheelTemplate { }
    public interface IGamepadTemplate { }
    public class Controller(ControllerType kind, Type template = null)
    {
        public ControllerType type => kind;
        public bool ImplementsTemplate<T>() => template == typeof(T);
    }
    public class Source(Controller device) { public Controller controller => device; }
    public class Player
    {
        public List<Source> Sources = [];
        public List<Source> GetCurrentInputSources(int id) => Sources;
    }
}

public class SoapboxCameraManager { public bool isFirstPerson; }
public class InputPlayerScriptableObject
{
    public static InputPlayerScriptableObject currentPlayer;
    public Rewired.Player player = new();
}
public class InputActionScriptableObject
{
    public InputPlayerScriptableObject Player = new();
    public bool buttonHeld;
    public int ID;
}
public class New_ControlCar
{
    public SoapboxCameraManager cameraManager = new();
    public InputActionScriptableObject SteerAction2 = new(), BrakeAction2 = new(), ArmsUpAction2 = new();
    public byte currentZeepkistState;
    public InputActionScriptableObject PitchAnalogAction = new();
    public InputActionScriptableObject SteerLimit10, SteerLimit20, SteerLimit30, SteerLimit40, SteerLimit50;
    public InputActionScriptableObject SteerLimit60, SteerLimit70, SteerLimit80, SteerLimit90, SteerLimit100;
    public InputActionScriptableObject GetSteerBasedOnCurrentState() => SteerAction2;
    public InputActionScriptableObject GetDownBasedOnCurrentState() => BrakeAction2;
    public InputActionScriptableObject GetUpBasedOnCurrentState() => ArmsUpAction2;
    public bool IsAnalogPitching() => true;
}

namespace TNRD.Zeepkist.GTR.Ghosting.Recording
{
    public partial class GhostRecorder
    {
        private readonly Setup _setupCar = new();
        private class Setup { public New_ControlCar cc = new(); }
        private bool GetRagdollState(New_ControlCar car) => _readyToReset.character.dead;

        internal void CheckDriving()
        {
            var car = _setupCar.cc;
            car.PitchAnalogAction.Player.player.Sources.Add(new(new(Rewired.ControllerType.Mouse)));
            StartDrivingCapture();
            Assert.Equal(DrivingDevice.None, _devices);
            car.SteerAction2.Player.player.Sources.Add(new(new(Rewired.ControllerType.Joystick, typeof(Rewired.IGamepadTemplate))));
            car.BrakeAction2.Player.player.Sources.Add(new(new(Rewired.ControllerType.Keyboard)));
            SampleDriving(car);
            Assert.Equal((DrivingDevice)3, _devices);
            car.SteerAction2.Player.player.Sources.Clear();
            car.ArmsUpAction2.Player.player.Sources.Add(new(new(Rewired.ControllerType.Joystick, typeof(Rewired.IRacingWheelTemplate))));
            SampleDriving(car);
            Assert.Equal((DrivingDevice)7, _devices);
            _readyToReset.character.dead = true;
            car.BrakeAction2.Player.player.Sources.Add(new(new(Rewired.ControllerType.Mouse)));
            SampleDriving(car);
            Assert.Equal((DrivingDevice)7, _devices);
            _readyToReset.character.dead = false;
            car.BrakeAction2.Player.player.Sources.Clear();
            car.currentZeepkistState = 3;
            SampleDriving(car);
            Assert.Equal((DrivingDevice)15, _devices);
            Assert.Equal(0, CameraType(car));
            car.cameraManager.isFirstPerson = true;
            Assert.Equal(1, CameraType(car));
            car.cameraManager = null;
            Assert.Equal(-1, CameraType(car));
        }
    }

    public class DrivingCaptureTests
    {
        [Fact]
        public void AccumulatesDrivingSourcesAndLocalViewChanges() =>
            new GhostRecorder(new ReadyToReset()).CheckDriving();
    }
}
