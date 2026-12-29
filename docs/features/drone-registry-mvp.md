# Feature: Drone Registry (MVP)

> **Status: implemented.** API: `api/drones` (see below). UI: list, detail,
> add/edit form. Seeded sign-in is unchanged.

## Goal

The first release does one thing: let the team keep track of the drones it
has. Users can see the stage each drone is in, open any drone to see its
status, nickname, components, known issues, and flight-test videos, and keep
that information up to date. Everything else in the wider project vision
(donations, requests, stock, assembly workflow, quality gates, shipment) is out
of scope until this registry is in use.

## Scope

In scope:

- create a drone manually from a code, drone type, and (once it has one) nickname;
- list drones with search and filters;
- view a drone's detail page;
- edit a drone's data, status, components, issues, and video links;
- find a drone by scanning its code (see [Drone code scanning](drone-code-scanning.md)).

Out of scope for the MVP (see the other feature documents for the long-term
plan): the status-transition workflow and approvals, donor and recipient data,
component stock and requests, assembly guides, QC checklists,
shipment tracking, notifications, and reporting. The component inventory and
request screens already built remain in the codebase but are not part of the
MVP experience.

## Drone record

| Field | Rules |
| --- | --- |
| Code | Required, unique. When adding a drone the form shows the fixed prefix `DABCN` and fills in the next sequential number (the highest `DABCN` number in use plus one; gaps are not filled). The user can replace it, typing only the number: `21` or `.21` gives `DABCN0021` (digits only, padded to four, at most six). A scanned code with another shape is kept as plain text; editing a drone shows the full code as text (for example `DABCN0001`). Compared case-insensitively. May be edited later; uniqueness is re-checked. |
| Nickname | Free text, at most 100 characters. Optional while the drone is `To order` or `To assemble`, required in every later status: an assembled drone has a name. Need not be unique, but the form warns about duplicates. Without a nickname the code is the title wherever the nickname would be, and the details say "No nickname yet". |
| Type | Required: `Analog` or `Digital`. Drives the default component list. |
| Status | One of the MVP statuses below. |
| Components | List of component entries, auto-loaded from the type and editable. |
| Issues | Zero or more issue records. |
| Flight-test videos | Zero or more links to cloud-stored videos. |
| Created / last updated | Set by the system. |

### Statuses

Statuses are set directly by the user, with no enforced transitions:

| Status | Meaning |
| --- | --- |
| To order | The drone is not here yet: its parts still have to be ordered, or are on their way. |
| To assemble | The drone's parts are here, but it is not assembled yet. |
| Assembled | Built and ready for flight tests. |
| In testing | Currently being flight-tested or checked. |
| Needs repair | Has at least one problem to fix before it can go on. |
| Awaiting shipment | Tested and packed, waiting to be sent to the recipient. |
| Shipped | On its way to the recipient. |
| Delivered | Received by the recipient. |

The statuses follow the workflow in the order above (lists, filters and the
summary use the same order); "Needs repair" can be set at any point. A new
drone starts as `To order` unless the user selects another status. Changing a
status records the date. The list shows drones in workflow order, then by code.

Earlier versions had `Available` and `Unavailable`. When a database from that
time is adopted by the versioned migrations (see
[ADR-0004](../decisions/0004-versioned-ef-migrations.md)), the same rework turns `Available` into `Assembled` and `Unavailable` into
`Needs repair`.

### Components

When a drone is created, its component list is filled in from the chosen type
and can then be changed freely for that drone. Changing the type of an existing
drone asks whether to replace the component list with the new type's defaults
or keep the current one.

Default lists follow the standard configurations, with the exact models taken
from the supplier invoice (see
[Drone component catalog](drone-component-catalog.md)):

- **Shared by both types:** frame, flight controller, ESC, motors, propellers,
  battery.
- **Digital adds:** Walksnail Avatar GT kit (video unit), Radiomaster BR4
  ExpressLRS receiver, two LHCP omnidirectional antennas, and a servo (Emax ES3054).
- **Analog adds:** analog camera, video transmitter, ELRS receiver, Lollipop
  antenna, and VTX pigtail cable.

The component name is chosen from a drop-down. The list comes from
`GET /api/drones/component-catalog`: the names of the default lists (with the
[alternative models](drone-component-catalog.md#alternative-models)) plus every
name already used on a drone, each with the models or notes known for it. "Other (type a name)" lets the user type a name
that is not in the list. The model or note is a drop-down too: it offers the
models known for the chosen name (for example the BR4 or the ELRS915 for
"Receiver"), "No model or note", and "Other (type a note)" for free text. When
the component catalog exists, this endpoint is
the one place to switch to it.

Each component entry holds a name, an optional model or detail note, and a
quantity. Users can add, edit, and remove entries on a single drone without
affecting the defaults or other drones. Editing the default lists per type is
not part of the MVP.

### Issues

An issue is a short record of a problem with a drone: title, optional
description, optional affected component, status (`Open` or `Resolved`), the
date it was reported, and the date it was resolved. Issues are never deleted,
so the history stays visible; a mistaken entry can be edited. A drone with open
issues is flagged in the list. Setting or clearing `Needs repair` is left to
the user and is not automatic.

### Flight-test videos

A video entry is a link to a video stored in OneDrive or a similar cloud
service, with an optional label and date. The application stores and opens the
link only; it does not upload, host, or check the video. Links must be valid
`https` URLs and open in a new tab. Access to the underlying file is controlled
by the cloud provider. A link can be edited or removed (removing deletes only
the link, never the video).

## API

| Method and path | Purpose |
| --- | --- |
| `GET /api/drones?search=&status=&type=` | List drones (in workflow order), with open-issue and video counts. |
| `GET /api/drones/summary` | Counts per status and per type for the list header and the filter chips. |
| `GET /api/drones/default-components/{type}` | Standard components for `Analog` or `Digital`. |
| `GET /api/drones/component-catalog` | Sorted component names with their known models or notes, for the editor drop-downs (default-list entries plus those used on drones). |
| `GET /api/drones/next-code` | `{ "code": "DABCN0022" }`: the next sequential code for the add-drone form. A suggestion, not a reservation; `code` is null when 999999 is used. Needs the permission to edit drones. |
| `GET /api/drones/by-code/{code}` | Drone with components, issues, and videos for an exact code (case-insensitive); used by [code scanning](drone-code-scanning.md). 404 `drone.code.notFound` if none. |
| `GET /api/drones/{id}` | Drone with components, issues, and videos. |
| `POST /api/drones` | Create; components default from the type when omitted. |
| `PUT /api/drones/{id}` | Edit code, nickname, type, status. 400 `drone.nickname.required` when a status from `Assembled` on has no nickname (also on create). |
| `PUT /api/drones/{id}/components` | Replace the drone's component list. |
| `POST/PUT /api/drones/{id}/issues[/{issueId}]` | Report or edit an issue (including resolving). |
| `POST/PUT/DELETE /api/drones/{id}/videos[/{videoId}]` | Add, edit, or remove a video link. |

Errors return `{ "code": "...", "message": "...", "args": {...} }` (the `code` is
translated by the web app; see [Localization](localization.md)) with 400 (invalid), 404 (not found),
409 (duplicate code, also when two requests race for the same code), or 500 (`server.error` with a `traceId`; see
[API errors, logging and health](../architecture/api-errors-logging-health.md)). Enums are sent as text (`InTesting`, `NeedsRepair`).

## Workflow

1. The user selects **Add drone**, keeps or changes the suggested code, and chooses
   the status and type. The nickname can wait until the drone is assembled.
2. The application shows the type's default components; the user may adjust
   them before or after saving.
3. The drone appears in the list. The user can open it to review or update any
   part of the record.
4. Issues and video links are added from the detail page as work happens.

## List, search, and filters

- The list shows code, nickname, type, status, and an open-issue indicator.
- A single search box matches drone code or nickname, case-insensitively and
  by partial text.
- Filters for status and type combine with each other and with the search.
- Each status and type chip shows how many drones in the whole registry have it
  (`GET /api/drones/summary`, which also returns `analog` and `digital`). While a
  filter or search is active, the toolbar shows "Showing N of M": the drones
  that match, out of all drones (hidden while the list is loading, so it never
  shows the count of the previous filter).
- The list opens with all drones in workflow order (to order first, delivered last), so the stage of every drone is visible at a glance. Results page or scroll
  sensibly as the fleet grows.
- Selecting a row opens the detail page; the detail page has an edit action
  for every section.

## Permissions

Any signed-in user may view and edit drones for the MVP. The existing login is
required. Role-based permissions and an audit trail are deferred; until then
the record shows only when it was last updated.

## Validation and rules

- Code cannot be blank and must be unique.
- Nickname cannot be blank from `Assembled` on. Going back to an earlier status
  keeps the nickname; it can be cleared only in `To order` and `To assemble`.
- Type must be `Analog` or `Digital`.
- Component quantities must be whole numbers of at least one.
- Video links must be `https` URLs.
- Drones are not deleted in the MVP; use `Delivered` (or a status that fits) instead, so records and
  links are preserved.

## Responsive behavior

The list, filters, forms, and detail page must work on smartphones, tablets,
laptops, and desktops. On narrow screens the list becomes stacked cards,
filters collapse into a compact control, and forms use a single column.
Layouts are verified at each of those sizes.

## Acceptance criteria

- A user can create a drone with only a code and a type, and sees the
  correct default components.
- The add-drone form opens with the next sequential number already filled in, and
  the user can save another number instead.
- Choosing `Assembled` or a later status for a drone without a nickname asks for
  the nickname and does not save without it.
- Creating a drone with an existing code is rejected with a clear message.
- Searching by part of a code or nickname finds the drone; status and type
  filters narrow the results and can be cleared.
- The detail page shows, in this order, the drone details, the flight test
  videos, then the components and issues (side by side from tablet width, one
  column on phones), and each can be edited and saved. There is no drone diagram.
- Section titles and their buttons stay inside the card in all four languages; a
  button that does not fit beside the title moves below it.
- Video links open the cloud-storage page in a new tab.
- All of the above work on phone, tablet, laptop, and desktop widths. The eight
  status tiles are two per row on phones and two rows of four from tablet width; the add-drone form is wider from laptop width so component
  model names fit. Verified by hand and by Playwright at 375, 768, 1366 and
  1920 px (#5).

## Decisions to make

- Confirm the status list and names above.
- Code is currently editable after creation; confirm or lock it.
- Choose the standard cloud provider and sharing permissions for flight videos.
- Decide when to add roles, an audit trail, and the wider
  build-tracking workflow.
