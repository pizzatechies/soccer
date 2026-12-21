/** Picks a vertical field of view that keeps the goal (or the aim span) on screen at any aspect. */
export const CameraFit = {
  minFov: 38,
  maxFov: 75,
  aimMinFov: 26,
  spanToFov: 1.9,
  defaultFov: 50,

  fit(aspect: number, halfWidth: number, distance: number): number | null {
    if (!(aspect > 0.01) || !(distance > 0.01) || !(halfWidth > 0) || !Number.isFinite(aspect)) return null;
    return (Math.atan(halfWidth / distance / aspect) * 360) / Math.PI;
  },

  verticalFov(aspect: number, halfWidth: number, distance: number): number {
    const fov = CameraFit.fit(aspect, halfWidth, distance);
    return fov === null ? CameraFit.defaultFov : Math.max(CameraFit.minFov, Math.min(CameraFit.maxFov, fov));
  },

  aimFov(aspect: number, halfWidth: number, distance: number, spanDegrees: number): number {
    let fov = CameraFit.fit(aspect, halfWidth, distance);
    if (fov === null) return CameraFit.defaultFov;
    if (spanDegrees > 0 && Number.isFinite(spanDegrees)) fov = Math.max(fov, spanDegrees * CameraFit.spanToFov);
    return Math.max(CameraFit.aimMinFov, Math.min(CameraFit.maxFov, fov));
  },
};
