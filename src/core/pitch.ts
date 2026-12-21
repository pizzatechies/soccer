/**
 * World frame for free kicks: the goal line is z = 0, the goal mouth faces -z, shots travel toward +z,
 * x is right and y is up. Distances in metres.
 */
export const Pitch = {
  goalHalfWidth: 3.66,
  goalHeight: 2.44,
  postRadius: 0.06,
  ballRadius: 0.11,
  netDepth: 2.0,
  wallDistance: 9.15,
  keeperLineZ: -0.35,
} as const;
