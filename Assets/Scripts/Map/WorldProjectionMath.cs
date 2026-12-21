using System;

namespace TiltedKnight.MapPreview
{
    /// <summary>Screen-space projection used by the browser game's P(x,y,z).</summary>
    public struct WorldScreenPoint
    {
        public double x, y, depth;
        public WorldScreenPoint(double x, double y, double depth)
        { this.x = x; this.y = y; this.depth = depth; }
    }

    /// <summary>
    /// Pure projection math shared by MapCameraRig and the browser-parity test.
    /// No Unity dependencies: the same calculations can be compiled in CI.
    /// </summary>
    public static class WorldProjectionMath
    {
        static WorldScreenPoint ProjectAt(double focusX, double focusZ, double distance,
            double fieldOfView, double angle, double pixelX, double pixelY,
            double pixelWidth, double pixelHeight, double x, double y, double z)
        {
            double radians = angle * Math.PI / 180.0;
            double sin = Math.Sin(radians), cos = Math.Cos(radians);
            double cameraY = sin * distance;
            double cameraZ = focusZ - cos * distance;
            double dy = y - cameraY, dz = z - cameraZ;
            double depth = Math.Max(0.3, -dy * sin + dz * cos);
            double vertical = dy * cos + dz * sin;
            double focal = (pixelHeight * 0.5) / Math.Tan(fieldOfView * Math.PI / 360.0);
            return new WorldScreenPoint(
                pixelX + pixelWidth * 0.5 + (x - focusX) * focal / depth,
                pixelY + pixelHeight * 0.5 + vertical * focal / depth,
                depth);
        }

        /// <summary>
        /// Browser mixed-camera projection. groundY is the actual ground elevation
        /// under this object; worldY is its absolute world-space height.
        /// </summary>
        public static WorldScreenPoint Project(double focusX, double focusZ, double distance,
            double fieldOfView, double floorAngle, double wallAngle, bool linked,
            double pixelX, double pixelY, double pixelWidth, double pixelHeight,
            double worldX, double worldY, double worldZ, double groundY)
        {
            if (linked || Math.Abs(floorAngle - wallAngle) < 0.000001)
                return ProjectAt(focusX, focusZ, distance, fieldOfView, floorAngle,
                    pixelX, pixelY, pixelWidth, pixelHeight, worldX, worldY, worldZ);

            WorldScreenPoint floorBase = ProjectAt(focusX, focusZ, distance, fieldOfView,
                floorAngle, pixelX, pixelY, pixelWidth, pixelHeight, worldX, groundY, worldZ);
            if (Math.Abs(worldY - groundY) < 0.000001) return floorBase;

            WorldScreenPoint wallPoint = ProjectAt(focusX, focusZ, distance, fieldOfView,
                wallAngle, pixelX, pixelY, pixelWidth, pixelHeight, worldX, worldY, worldZ);
            WorldScreenPoint wallBase = ProjectAt(focusX, focusZ, distance, fieldOfView,
                wallAngle, pixelX, pixelY, pixelWidth, pixelHeight, worldX, groundY, worldZ);
            // The browser's mixed P() projection returns screen X/Y only. For Unity hit
            // ordering, keep the depth of the ground anchor: it is stable for the whole
            // object and cannot cross behind the camera just because its wall-camera
            // vertical displacement is large.
            return new WorldScreenPoint(
                floorBase.x + wallPoint.x - wallBase.x,
                floorBase.y + wallPoint.y - wallBase.y,
                floorBase.depth);
        }
    }
}
