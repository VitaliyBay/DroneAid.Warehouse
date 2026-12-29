# Feature: Order list

> **Status: implemented** (Stage 3, [#89](https://github.com/VitaliyBay/DroneAid.Warehouse/issues/89)), agreed with the
> product owner on 2026-12-29.

## Goal

When several drones are planned, show exactly which parts to buy for them, in one list that can be printed or saved as
a PDF and checked against the purchase. Today the person opens each drone and adds up its components by hand.

## Workflow

1. On the drone list, a person with the permission selects **Order list**, next to **Add drone**.
2. The page shows every drone in **To order**, all ticked, and the parts they need together.
3. The person unticks drones whose parts are already ordered. The totals change at once.
4. **Print / save as PDF** opens the browser's print dialog with a clean list to check off on paper.

Opening or printing the list never changes a drone. When the parts arrive, the drones are moved to **To assemble** by
hand, as today.

## Example

Two Digital drones and one Analog drone with the [default components](drone-component-catalog.md) (shared parts and
receivers only):

| Item | To order |
| --- | --- |
| Frame, Pilotix PT10 V3 | 3 |
| Stack DIY Kit (flight controller + electronic speed controller) | 3 kits |
| Motor, Pilotix 3115 900KV | 12 |
| Propeller, HQProp LR 3-blade 10" | 3 packs (12 pieces needed) |
| Receiver, Radiomaster BR4 | 2 |
| Receiver, Pilotix ELRS915 | 1 |
| Battery | 3, no model chosen |

## Rules

### Which drones

- Only drones in **To order** are offered. The status also covers drones whose parts are on their way
  ([ADR-0008](../decisions/0008-to-assemble-status-and-optional-nickname.md)), so the page asks the person to untick
  those. There is no "Ordered" status.
- Each drone shows its code, nickname if it has one, type and the date it was added.
- The search and filters of the drone list do not affect this page.
- With no drones in To order, the page says so. With no drones or no parts to list, there is nothing to print.

### Counting

- The list counts the components **recorded on each drone**, not the defaults of its type.
- Rows are added together only when both the name and the model match, ignoring letter case and outer spaces. Different
  models are always separate rows.
- A component without a model is listed as **No model chosen**.
- A ticked drone without components is named in a warning.
- Parts the drone record does not have, such as fasteners, are not in the list.

### Kits and packs

- Parts sold together or in packs are shown as the number of kits or packs to buy, with the parts or pieces the drones
  need from them.
- Known kits and packs:

  | Sold as | Contains |
  | --- | --- |
  | Stack DIY Kit (SKU 5201) | 1 flight controller (Pilotix F405 V3) + 1 electronic speed controller (Pilotix 60A V1.0 4-in-1) |
  | HQProp LR 3-blade 10" pack (SKU LR10X5X3B-GRN/2) | 4 propellers, 2 CCW + 2 CW |

- They are defined in the API (`Inventory/OrderListCalculator.cs`) and apply only to those exact models. Any other part
  is counted in pieces.
- An incomplete pack is rounded up: 5 propellers are 2 packs.
- For a kit, buy as many as its most needed part: 3 flight controllers and 2 speed controllers from the kit are 3 kits.

### Printout

- It holds the date and time, the ticked drones' codes, the number of Digital and Analog drones, and one row per item
  with an empty tick box, name, model and quantity, and the warning about drones without components. It has no menu, buttons or
  unticked drones.
- It is a snapshot: later changes to the drones do not reach it, which is why it shows the date and time.

## Access

- New permission `order-list.view`. By default only the **super administrator** has it, who can give it to single
  accounts on the accounts screen ([Identification and access](identification-and-access.md)).
- The page also needs `drones.view`, because it shows drones. Without both permissions the button is hidden and the API
  answers 403.
- The permission controls who gets this tool. It does not hide the components, which anyone with `drones.view` can
  already see on each drone.

## Names

| English | Ukrainian | Spanish | Catalan |
| --- | --- | --- | --- |
| Order list | Список для замовлення | Lista de pedido | Llista de comanda |
| See the order list (permission) | Бачити список для замовлення | Ver la lista de pedido | Veure la llista de comanda |
| Print / save as PDF | Друк / зберегти як PDF | Imprimir / guardar como PDF | Imprimeix / desa com a PDF |
| No model chosen | Модель не вибрано | Sin modelo elegido | Sense model triat |

Labels follow the chosen language. Component names and models are shown as everywhere else in the app
([Localization](localization.md)).

## Technical notes

- `GET /api/order-list?excluded={droneId}` (repeatable) returns every drone in To order and the items for all of them
  except the excluded ones. The API does the counting; the web app only shows the result.
- If the totals cannot be loaded after a change of ticks, the old ones are hidden, so they are never taken for current.
- The PDF comes from the browser's print function and a print stylesheet. This needs no PDF package and prints Cyrillic.
- No new table or migration.
- Usable on phone, tablet, laptop and desktop; on a phone the model is below the name, without sideways scrolling.

## Out of scope for the first version

- Prices, suppliers, spare parts, and parts for drones in Needs repair.
- Subtracting parts in stock. Stock belongs to
  [Component inventory and requests](component-inventory-and-requests.md).
- Saved orders, saved tick marks, order history and partial deliveries.
- A CSV or spreadsheet file.

## Known limits

- Two people can order for the same drones; the app does not prevent it.
- A drone moved back to To order appears with its full component list, even if only one part is missing.
