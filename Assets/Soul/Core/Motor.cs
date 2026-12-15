using System;

namespace Soul
{
    public sealed class Motor
    {
        public const double Step = 1.0 / 120;
        public const double Radius = 0.31, Standing = 1.82, Ducking = 1.04;
        public const double Radians = Math.PI / 180;
        public readonly Tuning Tune;
        public Block[] Solids { get; internal set; }
        public V Position { get; private set; }
        public V Velocity { get; private set; }
        public double Yaw { get; private set; }
        public double Pitch { get; private set; }
        public bool Grounded { get; private set; }
        public bool Low { get; private set; }
        public bool Running { get; private set; }
        public double Height { get { return Low ? Ducking : Standing; } }
        public double Speed { get { return Math.Sqrt(Velocity.X * Velocity.X + Velocity.Z * Velocity.Z); } }
        public double Stride { get; private set; }
        public V Sight { get { return new V(0, -Math.Sin(Pitch), Math.Cos(Pitch)).Turn(Yaw); } }
        public V Eye { get { return Position + V.Up * (Height - 0.20); } }

        readonly VirtualBody body;

        public Motor(Tuning tune, Block[] solids, V spawn, VirtualBody body = null)
        {
            this.body = body;
            Tune = tune;
            Solids = solids;
            Position = spawn;
            Pitch = 10 * Radians;
            Tick(new InputFrame());
        }

        public void Look(double dx, double dy, int sensitivity)
        {
            double factor = 0.012 * sensitivity * Radians;
            Yaw = (Yaw + dx * factor) % (2 * Math.PI);
            Pitch = Math.Max(-55 * Radians, Math.Min(72 * Radians, Pitch + dy * factor));
        }

        public void Aim(double yaw, double pitch)
        {
            Yaw = yaw % (2 * Math.PI);
            Pitch = Math.Max(-55 * Radians, Math.Min(72 * Radians, pitch));
        }

        public void ApplyPose(V position, V velocity, double stride, bool grounded, bool low, bool running)
        {
            Position = position;
            Velocity = velocity;
            Stride = stride;
            Grounded = grounded;
            Low = low;
            Running = running;
        }

        public V CameraPosition()
        {
            V delta = V.Right.Turn(Yaw) * 0.62 - Sight * Tune.CameraDistance;
            double t = 1;
            foreach (var b in Solids) t = Math.Min(t, b.CameraFraction(Eye, delta));
            return Eye + delta * t;
        }

        bool CanStand()
        {
            foreach (var b in Solids)
                if (b.OverlapsXZ(Position, Radius) && b.Max.Y > Position.Y && b.Min.Y < Position.Y + Standing)
                    return false;
            return true;
        }

        // Resolve each horizontal axis separately so motion along walls stays free.
        double Slide(V p, double move, bool xAxis)
        {
            double at = xAxis ? p.X : p.Z;
            double next = at + move;
            foreach (var b in Solids)
            {
                if (p.Y >= b.Max.Y || p.Y + Height <= b.Min.Y) continue;
                if (xAxis ? (p.Z + Radius <= b.Min.Z || p.Z - Radius >= b.Max.Z)
                          : (p.X + Radius <= b.Min.X || p.X - Radius >= b.Max.X)) continue;
                double lo = (xAxis ? b.Min.X : b.Min.Z) - Radius;
                double hi = (xAxis ? b.Max.X : b.Max.Z) + Radius;
                if (at <= lo) next = Math.Min(next, lo);
                if (at >= hi) next = Math.Max(next, hi);
            }
            return next;
        }

        public void Tick(InputFrame input)
        {
            Low = input.Crouch || (Low && !CanStand());
            Running = !Low && input.Dash;
            double speed = Low ? Tune.Crouch : Running ? Tune.Dash : Tune.Walk;
            if (body != null) speed *= body.SpeedFactor;
            V direction = new V(input.Side, 0, input.Forward).Unit.Turn(Yaw);
            V delta = direction * (speed * Step);
            V start = Position;
            double x = Slide(start, delta.X, true);
            double z = Slide(new V(x, start.Y, start.Z), delta.Z, false);
            double vy = Velocity.Y;
            if (Grounded && input.Jump && !Low) vy = Math.Sqrt(2 * Tune.Gravity * (body == null ? Tune.Jump : body.JumpHeight));
            double y = start.Y + vy * Step - 0.5 * Tune.Gravity * Step * Step;
            vy -= Tune.Gravity * Step;
            Grounded = false;
            foreach (var b in Solids)
            {
                if (!b.OverlapsXZ(new V(x, y, z), Radius)) continue;
                if (start.Y >= b.Max.Y && y <= b.Max.Y)
                {
                    y = b.Max.Y;
                    vy = 0;
                    Grounded = true;
                }
                else if (start.Y + Height <= b.Min.Y && y + Height >= b.Min.Y)
                {
                    y = b.Min.Y - Height;
                    vy = 0;
                }
            }
            Position = new V(x, y, z);
            Velocity = new V((x - start.X) / Step, vy, (z - start.Z) / Step);
            if (Grounded) Stride += Speed * Step * (Low ? 4.6 : Running ? 2.6 : 3.4);
        }
    }
}
