export type DroneType = 'Analog' | 'Digital';
export type DroneStatus =
  | 'ToOrder'
  | 'ToAssemble'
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
  { value: 'ToAssemble', css: 'da-status-unavailable' },
  { value: 'Assembled', css: 'da-status-available' },
  { value: 'InTesting', css: 'da-status-testing' },
  { value: 'NeedsRepair', css: 'da-status-repair' },
  { value: 'AwaitingShipment', css: 'da-status-shipping' },
  { value: 'Shipped', css: 'da-status-shipping' },
  { value: 'Delivered', css: 'da-status-delivered' }
];

/** An assembled drone has a name; before that its code is enough. The API enforces the same rule. */
export function needsNickname(status: DroneStatus): boolean {
  return status !== 'ToOrder' && status !== 'ToAssemble';
}

export function statusClass(status: DroneStatus): string {
  return DRONE_STATUSES.find((item) => item.value === status)?.css ?? '';
}

/** What the API allows one person to do (names match the API's permissions). */
export type Permission =
  | 'drones.view'
  | 'drones.edit'
  | 'stock.view'
  | 'stock.manage'
  | 'users.manage'
  | 'donor-links.manage'
  | 'order-list.view';

export const PERMISSIONS: readonly Permission[] = [
  'drones.view',
  'drones.edit',
  'stock.view',
  'stock.manage',
  'users.manage',
  'donor-links.manage',
  'order-list.view'
];

export type RoleName = 'SuperAdmin' | 'Mentor' | 'MentorViewer';

export interface LoginResponse {
  userName: string;
  role: string;
  permissions: Permission[];
  /** True while the password is a temporary one: only changing it works until then. */
  mustChangePassword: boolean;
}

export type DonorLinkStatus = 'Active' | 'Expired' | 'Revoked' | 'Blocked';

export interface DonorLink {
  id: string;
  droneId: string;
  status: DonorLinkStatus;
  createdAtUtc: string;
  expiresAtUtc: string;
  revokedAtUtc: string | null;
}

/** Returned once when a link is created: the secret path and the passcode cannot be looked up later. */
export interface CreatedDonorLink {
  link: DonorLink;
  path: string;
  passcode: string;
}

/** What a donor sees of one drone. */
export interface DonorDrone {
  code: string;
  /** Null while the drone has no name yet (only before it is assembled). */
  nickname: string | null;
  type: DroneType;
  status: DroneStatus;
  statusChangedAtUtc: string;
  linkExpiresAtUtc: string;
  components: { name: string; detail: string | null; quantity: number }[];
  videos: { url: string; label: string | null; testedOn: string | null }[];
}

export interface UserAccount {
  id: string;
  userName: string;
  role: RoleName;
  isActive: boolean;
  mustChangePassword: boolean;
  lockedUntilUtc: string | null;
  extraPermissions: Permission[];
  removedPermissions: Permission[];
  permissions: Permission[];
  createdAtUtc: string;
}

export interface RoleInfo {
  role: RoleName;
  permissions: Permission[];
}

export interface UserWithTemporaryPassword {
  user: UserAccount;
  temporaryPassword: string;
}

export interface UserUpdate {
  role: RoleName;
  isActive: boolean;
  extraPermissions: Permission[];
  removedPermissions: Permission[];
}

export interface ComponentInput {
  name: string;
  detail: string | null;
  quantity: number;
}

export interface DroneSummary {
  id: string;
  code: string;
  nickname: string | null;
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
  nickname: string | null;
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
  toAssemble: number;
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

/** How an item is bought: single pieces, packs of one part, or kits of several parts. */
export type OrderUnit = 'Piece' | 'Pack' | 'Kit';

export interface OrderListPart {
  name: string;
  model: string | null;
  quantity: number;
}

export interface OrderListItem extends OrderListPart {
  unit: OrderUnit;
  /** For a pack or a kit: the pieces the drones need from it. */
  parts: OrderListPart[];
}

/** The parts to buy for the included drones, as they were at generatedAtUtc. */
export interface OrderList {
  generatedAtUtc: string;
  analogCount: number;
  digitalCount: number;
  drones: {
    id: string;
    code: string;
    nickname: string | null;
    type: DroneType;
    createdAtUtc: string;
    included: boolean;
    hasComponents: boolean;
  }[];
  items: OrderListItem[];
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
