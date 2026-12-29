import { countFor, countForType, DRONE_STATUSES, DroneStatusSummary, needsNickname, statusClass } from './models';

const summary: DroneStatusSummary = {
  total: 10,
  toOrder: 1,
  toAssemble: 11,
  assembled: 2,
  inTesting: 3,
  needsRepair: 4,
  awaitingShipment: 5,
  shipped: 6,
  delivered: 7,
  analog: 8,
  digital: 9
};

describe('drone statuses', () => {
  it('lists the workflow in order', () => {
    expect(DRONE_STATUSES.map((item) => item.value)).toEqual([
      'ToOrder',
      'ToAssemble',
      'Assembled',
      'InTesting',
      'NeedsRepair',
      'AwaitingShipment',
      'Shipped',
      'Delivered'
    ]);
  });

  it('needs a nickname from Assembled on', () => {
    expect(DRONE_STATUSES.map((item) => item.value).filter((status) => !needsNickname(status))).toEqual(['ToOrder', 'ToAssemble']);
  });

  it('gives every status a chip class and only the repair status the problem colour', () => {
    expect(DRONE_STATUSES.every((item) => item.css.startsWith('da-status-'))).toBeTrue();
    expect(DRONE_STATUSES.filter((item) => item.css === 'da-status-repair').map((item) => item.value)).toEqual(['NeedsRepair']);
  });

  it('finds the chip class of a status', () => {
    expect(statusClass('InTesting')).toBe('da-status-testing');
    expect(statusClass('Delivered')).toBe('da-status-delivered');
    expect(statusClass('Nope' as never)).toBe('');
  });

  it('reads the count of each status from the summary', () => {
    const counts = DRONE_STATUSES.map((item) => countFor(summary, item.value));
    expect(counts).toEqual([1, 11, 2, 3, 4, 5, 6, 7]);
  });

  it('reads the count of each type from the summary', () => {
    expect(countForType(summary, 'Analog')).toBe(8);
    expect(countForType(summary, 'Digital')).toBe(9);
  });
});
