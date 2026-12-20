import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FormArray } from '@angular/forms';

import { ComponentCatalogEntry } from '../core/models';
import {
  buildComponentGroup,
  ComponentGroup,
  ComponentsEditorComponent,
  readComponents,
  setComponents
} from './components-editor.component';

describe('component rows', () => {
  it('needs a name and a whole quantity of at least 1', () => {
    const row = buildComponentGroup();
    expect(row.controls.name.hasError('required')).toBeTrue();

    row.controls.name.setValue('Frame');
    expect(row.valid).toBeTrue();

    row.controls.quantity.setValue(0);
    expect(row.controls.quantity.hasError('min')).toBeTrue();
    row.controls.quantity.setValue(1.5);
    expect(row.controls.quantity.hasError('pattern')).toBeTrue();
    row.controls.quantity.setValue(4);
    expect(row.valid).toBeTrue();
  });

  it('limits the name to 200 and the note to 500 characters', () => {
    const row = buildComponentGroup({ name: 'x'.repeat(201), detail: 'y'.repeat(501) });
    expect(row.controls.name.hasError('maxlength')).toBeTrue();
    expect(row.controls.detail.hasError('maxlength')).toBeTrue();
    row.patchValue({ name: 'x'.repeat(200), detail: 'y'.repeat(500) });
    expect(row.valid).toBeTrue();
  });

  it('replaces all rows with the given items', () => {
    const rows = new FormArray<ComponentGroup>([buildComponentGroup({ name: 'Old' })]);
    setComponents(rows, [
      { name: 'Frame', quantity: 1 },
      { name: 'Motor', detail: 'Pilotix', quantity: 4 }
    ]);
    expect(rows.length).toBe(2);
    expect(rows.at(1).getRawValue()).toEqual({ name: 'Motor', detail: 'Pilotix', quantity: 4 });
  });

  it('reads trimmed values and turns an empty note into null', () => {
    const rows = new FormArray<ComponentGroup>([
      buildComponentGroup({ name: '  Frame ', detail: '   ', quantity: 2 }),
      buildComponentGroup({ name: 'Motor', detail: ' Pilotix 3115 ', quantity: 4 })
    ]);
    expect(readComponents(rows)).toEqual([
      { name: 'Frame', detail: null, quantity: 2 },
      { name: 'Motor', detail: 'Pilotix 3115', quantity: 4 }
    ]);
  });
});

describe('ComponentsEditorComponent', () => {
  const catalog: ComponentCatalogEntry[] = [
    { name: 'Frame', models: ['Pilotix PT10 V3'] },
    { name: 'Receiver', models: ['Pilotix ELRS915', 'Radiomaster BR4'] }
  ];
  let fixture: ComponentFixture<ComponentsEditorComponent>;
  let http: HttpTestingController;
  let rows: FormArray<ComponentGroup>;

  async function create(items: { name: string; detail?: string; quantity?: number }[]): Promise<void> {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    rows = new FormArray<ComponentGroup>([]);
    setComponents(rows, items);
    fixture = TestBed.createComponent(ComponentsEditorComponent);
    fixture.componentRef.setInput('rows', rows);
    fixture.detectChanges();
    http.expectOne('/api/drones/component-catalog').flush(catalog);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const element = () => fixture.nativeElement as HTMLElement;
  const select = (id: string) => element().querySelector<HTMLSelectElement>(`select#${id}`);
  const optionTexts = (id: string) => Array.from(select(id)?.options ?? []).map((option) => option.text.trim());

  beforeEach(() => localStorage.setItem('droneaid.language', 'en'));
  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  it('offers the catalog names in the name drop-down and selects the row name', async () => {
    await create([{ name: 'Receiver', detail: 'Radiomaster BR4' }]);

    expect(optionTexts('cn-0')).toEqual(jasmine.arrayContaining(['Frame', 'Receiver']));
    expect(select('cn-0')!.value).toBe('Receiver');
  });

  it('offers the models known for the chosen name and selects the row note', async () => {
    await create([{ name: 'Receiver', detail: 'Radiomaster BR4' }]);

    expect(optionTexts('cd-0')).toEqual(jasmine.arrayContaining(['Pilotix ELRS915', 'Radiomaster BR4']));
    expect(optionTexts('cd-0')).not.toContain('Pilotix PT10 V3');
    expect(select('cd-0')!.value).toBe('Radiomaster BR4');
  });

  it('shows a name that is not in the catalog as a text box', async () => {
    await create([{ name: 'Gimbal', detail: 'Home-made' }]);

    expect(select('cn-0')).toBeNull();
    expect(element().querySelector<HTMLInputElement>('input#cn-0')!.value).toBe('Gimbal');
    expect(element().querySelector<HTMLInputElement>('input#cd-0')!.value).toBe('Home-made');
  });

  it('puts the chosen name into the row and drops a model that belonged to the old name', async () => {
    await create([{ name: 'Receiver', detail: 'Radiomaster BR4' }]);

    const names = select('cn-0')!;
    names.value = 'Frame';
    names.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    expect(rows.at(0).controls.name.value).toBe('Frame');
    expect(rows.at(0).controls.detail.value).toBe('');
  });

  it('keeps a note the user typed when the name changes', async () => {
    await create([{ name: 'Receiver', detail: 'Handwritten note' }]);

    const names = select('cn-0')!;
    names.value = 'Frame';
    names.dispatchEvent(new Event('change'));

    expect(rows.at(0).controls.detail.value).toBe('Handwritten note');
  });

  it('switches to typing a name with "Other" and back to the list', async () => {
    await create([{ name: 'Frame' }]);

    const names = select('cn-0')!;
    names.value = '__other__';
    names.dispatchEvent(new Event('change'));
    fixture.detectChanges();
    expect(element().querySelector('input#cn-0')).not.toBeNull();
    expect(rows.at(0).controls.name.value).toBe('');

    element().querySelector<HTMLButtonElement>('button.pick-list')!.click();
    fixture.detectChanges();
    expect(select('cn-0')).not.toBeNull();
  });

  it('adds and removes rows', async () => {
    await create([{ name: 'Frame' }, { name: 'Receiver' }]);

    const buttons = Array.from(element().querySelectorAll<HTMLButtonElement>('button'));
    buttons.find((button) => button.textContent!.includes('Add component'))!.click();
    fixture.detectChanges();
    expect(rows.length).toBe(3);

    element().querySelectorAll<HTMLButtonElement>('button[aria-label^="Remove component"]')[0].click();
    fixture.detectChanges();
    expect(rows.length).toBe(2);
    expect(rows.at(0).controls.name.value).toBe('Receiver');
  });

  it('says so when there are no components', async () => {
    await create([]);
    expect(element().textContent).toContain('No components yet.');
  });
});
