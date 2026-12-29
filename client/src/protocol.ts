// The JSON messages. server/Messages.cs describes the same ones.

export interface Welcome { type: 'welcome'; id: number; width: number; height: number; tickRate: number }
export interface State { type: 'state'; tick: number; ships: ShipState[] }
export interface ShipState {
  id: number; color: number; x: number; y: number; angle: number; thrust: boolean; brake: boolean;
  /** 0 to 100. A ship with no health left is destroyed until respawnIn, in seconds, has passed. */
  health: number; shield: number; respawnIn: number;
  /** Just came back and can't be hurt for a moment. */
  protected: boolean;
}
export interface Input { left: boolean; right: boolean; thrust: boolean; brake: boolean }
