export type DroneType = 'Analog' | 'Digital';
export type DroneStatus =
  | 'ToOrder'
  | 'Assembled'
  | 'InTesting'
  | 'NeedsRepair'
  | 'AwaitingShipment'
  | 'Shipped'
  | 'Delivered';
export type IssueStatus = 'Open' | 'Resolved';

export const DRONE_TYPES: DroneType[] = ['Analog', 'Digital'];

/** The drone workflow, in order. */
export const DRONE_STATUSES: { value: DroneStatus; css: string }[] = [
  { value: 'ToOrder', css: 'da-status-unavailable' },
  { value: 'Assembled', css: 'da-status-available' },
  { value: 'InTesting', css: 'da-status-testing' },
  { value: 'NeedsRepair', css: 'da-status-repair' },
  { value: 'AwaitingShipment', css: 'da-status-shipping' },
  { value: 'Shipped', css: 'da-status-shipping' },
  { value: 'Delivered', css: 'da-status-delivered' }
];

export function statusClass(status: DroneStatus): string {
  return DRONE_STATUSES.find((item) => item.value === status)?.css ?? '';
}

export interface LoginResponse {
  userName: string;
  role: string;
}

export interface ComponentInput {
  name: string;
  detail: string | null;
  quantity: number;
}

export interface DroneSummary {
  id: string;
  code: string;
  nickname: string;
  type: DroneType;
  status: DroneStatus;
  componentCount: number;
  openIssueCount: number;
  videoCount: number;
  updatedAtUtc: string;
}

export interface DroneComponent {
  id: string;
  name: string;
  detail: string | null;
  quantity: number;
}

export interface DroneIssue {
  id: string;
  title: string;
  description: string | null;
  componentName: string | null;
  status: IssueStatus;
  reportedAtUtc: string;
  resolvedAtUtc: string | null;
}

export interface DroneVideo {
  id: string;
  url: string;
  label: string | null;
  testedOn: string | null;
  addedAtUtc: string;
}

export interface DroneDetail {
  id: string;
  code: string;
  nickname: string;
  type: DroneType;
  status: DroneStatus;
  statusChangedAtUtc: string;
  createdAtUtc: string;
  updatedAtUtc: string;
  components: DroneComponent[];
  issues: DroneIssue[];
  videos: DroneVideo[];
}

export interface DroneStatusSummary {
  total: number;
  toOrder: number;
  assembled: number;
  inTesting: number;
  needsRepair: number;
  awaitingShipment: number;
  shipped: number;
  delivered: number;
  analog: number;
  digital: number;
}

/** How many drones have the given status, from the summary the API returns. */
export function countFor(summary: DroneStatusSummary, status: DroneStatus): number {
  const key = (status.charAt(0).toLowerCase() + status.slice(1)) as keyof DroneStatusSummary;
  return summary[key];
}

export interface DroneFilters {
  search: string;
  status: DroneStatus | '';
  type: DroneType | '';
}

/** A component name with the models or notes known for it. */
export interface ComponentCatalogEntry {
  name: string;
  models: string[];
}

/** How many drones have the given type, from the summary the API returns. */
export function countForType(summary: DroneStatusSummary, type: DroneType): number {
  return type === 'Analog' ? summary.analog : summary.digital;
}
