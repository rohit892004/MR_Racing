namespace RoomRacer
{
    public enum Driver
    {
        Player,

        /// <summary>The car waits. The player can already steer and play with the gas.</summary>
        Nobody,

        /// <summary>The car drives itself, for a lap of honour or behind the menu.</summary>
        Robot,
    }

    /// <summary>Decides who drives the car.</summary>
    public sealed class DriverSwitch : ICarRule
    {
        const float RobotGas = 0.7f;

        readonly CarOnTrack racer;

        public DriverSwitch(CarOnTrack racer) => this.racer = racer;

        public Driver Driver { get; set; } = Driver.Nobody;

        public CarControls Apply(CarControls wish)
        {
            switch (Driver)
            {
                case Driver.Player: return wish;
                case Driver.Robot: return racer.Path.IsClosed ? RobotCarInput.Drive(racer.Car, racer.Path, racer.Place, RobotGas) : default;
                default: return new CarControls { steer = wish.steer };
            }
        }
    }
}
