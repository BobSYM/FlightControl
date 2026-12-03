using System.Numerics;

namespace FlightControl;

public sealed record Controls(float Lift = 0, float Yaw = 0, float Pitch = 0, float Roll = 0,
    bool Armed = false, bool Wind = false, bool Paused = false, int Reset = 0)
{
    public bool Valid => new[] { Lift, Yaw, Pitch, Roll }.All(x => x is >= -1 and <= 1);
}

public sealed class Simulation
{
    public const float Dt = 1f / 240, Mass = 1.25f, Gravity = 9.81f;
    // Body frame: +X right, +Y up, -Z nose. Alternating rotors counter-rotate.
    static readonly Vector3[] Arms = [new(-.24f, 0, -.24f), new(.24f, 0, -.24f),
        new(.24f, 0, .24f), new(-.24f, 0, .24f)];
    static readonly Vector3 Inertia = new(.042f, .075f, .042f);
    public Vector3 Position { get; private set; } = new(0, .125f, 0);
    public Vector3 Velocity { get; private set; }
    public Quaternion Rotation { get; private set; } = Quaternion.Identity;
    public Vector3 Rates { get; private set; }
    public float[] Thrust { get; } = new float[4];
    public double Time { get; private set; }

    public void Step(Controls c)
    {
        if (c.Paused) return;
        var inv = Quaternion.Conjugate(Rotation);
        var nose = Vector3.Transform(-Vector3.UnitZ, Rotation);
        float heading = MathF.Atan2(-nose.X, -nose.Z);
        var desiredUp = Vector3.Transform(Vector3.Normalize(new Vector3(.5f*c.Roll, 1, -.5f*c.Pitch)),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, heading));
        var tiltError = Vector3.Cross(Vector3.UnitY, Vector3.Transform(desiredUp, inv));
        var moment = new Vector3(3*tiltError.X - .62f*Rates.X, .48f*(-1.8f*c.Yaw - Rates.Y),
            3*tiltError.Z - .62f*Rates.Z);
        var up = Vector3.Transform(Vector3.UnitY, Rotation);
        float collective = Mass*(Gravity + 3*(3*c.Lift - Velocity.Y))/Math.Max(.55f, up.Y);
        var wind = c.Wind ? new Vector3(3 + MathF.Sin((float)Time*.7f), 0, 1.6f) : Vector3.Zero;
        var air = Velocity - wind;
        var force = -Mass*Gravity*Vector3.UnitY - .09f*air.Length()*air;
        var torque = -.025f*Rates;
        for (int i = 0; i < 4; i++)
        {
            var r = Arms[i];
            int spin = i % 2 == 0 ? 1 : -1;
            float target = (collective - moment.X/r.Z + moment.Z/r.X + spin*moment.Y/.032f)/4;
            Thrust[i] += ((c.Armed ? Math.Clamp(target, 0, 7.5f) : 0) - Thrust[i])*(1-MathF.Exp(-Dt/.055f));
            force += up*Thrust[i];
            torque += new Vector3(-r.Z, spin*.032f, r.X)*Thrust[i];
            var foot = new Vector3(.74f*r.X, -.125f, .74f*r.Z);
            var offset = Vector3.Transform(foot, Rotation);
            float depth = -(Position.Y + offset.Y);
            if (depth <= 0) continue;
            var footVelocity = Velocity + Vector3.Transform(Vector3.Cross(Rates, foot), Rotation);
            float normal = Math.Max(0, 3400*depth - 42*footVelocity.Y);
            var slide = new Vector3(footVelocity.X, 0, footVelocity.Z);
            var contact = normal*Vector3.UnitY - slide*Math.Min(32, .62f*normal/Math.Max(.001f, slide.Length()));
            force += contact;
            torque += Vector3.Cross(foot, Vector3.Transform(contact, inv));
        }
        Velocity += force*(Dt/Mass);
        Position += Velocity*Dt;
        Rates += (torque - Vector3.Cross(Rates, Inertia*Rates))/Inertia*Dt;
        float speed = Rates.Length();
        if (speed > 1e-7f)
            Rotation = Quaternion.Normalize(Rotation*Quaternion.CreateFromAxisAngle(Rates/speed, speed*Dt));
        Time += Dt;
    }

    public object Snapshot() => new { time = Time, p = new[] {Position.X, Position.Y, Position.Z},
        q = new[] {Rotation.X, Rotation.Y, Rotation.Z, Rotation.W}, v = new[] {Velocity.X, Velocity.Y, Velocity.Z},
        motors = Thrust };
}
