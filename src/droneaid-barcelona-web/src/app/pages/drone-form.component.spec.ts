import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

import { DroneDetail } from '../core/models';
import { DroneFormComponent } from './drone-form.component';

describe('DroneFormComponent', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(async () => {
    localStorage.setItem('droneaid.language', 'en');
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([
          { path: 'drones/new', component: DroneFormComponent },
          { path: 'drones/:id/edit', component: DroneFormComponent },
          { path: 'drones/:id', children: [] },
          { path: 'drones', children: [] }
        ])
      ]
    });
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => {
    http.verify();
    localStorage.clear();
  });

  async function open(url: string, nextCode: string | null = null): Promise<DroneFormComponent> {
    const component = await harness.navigateByUrl(url, DroneFormComponent);
    if (!url.includes('code=')) {
      http.expectOne('/api/drones/next-code').flush({ code: nextCode });
    }
    http.expectOne((request) => request.url === '/api/drones').flush([{ id: 'other', nickname: 'Falcon' }]);
    harness.detectChanges();
    return component;
  }

  const typeInto = (input: HTMLInputElement, value: string) => {
    input.value = value;
    input.dispatchEvent(new Event('input'));
    harness.detectChanges();
  };

  describe('new drone', () => {
    it('shows the fixed DABCN prefix and a number field', async () => {
      await open('/drones/new');

      const root = harness.routeNativeElement!;
      expect(root.querySelector('.code-prefix')!.textContent).toContain('DABCN');
      expect(root.querySelector<HTMLInputElement>('input#code')!.inputMode).toBe('numeric');
    });

    it('builds the full code from the typed number', async () => {
      const component = await open('/drones/new');
      const input = harness.routeNativeElement!.querySelector<HTMLInputElement>('input#code')!;

      typeInto(input, '.21');

      expect(component.form.controls.code.value).toBe('DABCN0021');
      expect(input.value).toBe('21');
      expect(harness.routeNativeElement!.textContent).toContain('DABCN0021');
    });

    it('has no code until a number is typed, and then asks for it', async () => {
      const component = await open('/drones/new');
      const input = harness.routeNativeElement!.querySelector<HTMLInputElement>('input#code')!;

      expect(component.form.controls.code.value).toBe('');
      typeInto(input, 'abc');
      expect(component.form.controls.code.value).toBe('');
      expect(component.form.controls.code.hasError('required')).toBeTrue();
    });

    it('suggests the next number, which the user can replace', async () => {
      const component = await open('/drones/new', 'DABCN0022');
      const root = harness.routeNativeElement!;
      const input = root.querySelector<HTMLInputElement>('input#code')!;

      expect(input.value).toBe('0022');
      expect(component.form.controls.code.value).toBe('DABCN0022');
      expect(root.querySelector('#code-hint')!.textContent).toContain('next number in order');

      typeInto(input, '30');
      expect(component.form.controls.code.value).toBe('DABCN0030');
      expect(root.querySelector('#code-hint')!.textContent).not.toContain('next number in order');
    });

    it('keeps what the user typed before the suggestion arrived', async () => {
      const component = await harness.navigateByUrl('/drones/new', DroneFormComponent);
      http.expectOne((request) => request.url === '/api/drones').flush([]);
      harness.detectChanges();
      typeInto(harness.routeNativeElement!.querySelector<HTMLInputElement>('input#code')!, '30');

      http.expectOne('/api/drones/next-code').flush({ code: 'DABCN0022' });

      expect(component.form.controls.code.value).toBe('DABCN0030');
    });

    it('leaves the number empty when the suggestion cannot be loaded', async () => {
      const component = await harness.navigateByUrl('/drones/new', DroneFormComponent);
      http.expectOne((request) => request.url === '/api/drones').flush([]);
      http.expectOne('/api/drones/next-code').flush(null, { status: 500, statusText: 'Server Error' });

      expect(component.form.controls.code.value).toBe('');
      expect(component.error()).toBe('');
    });

    it('fills in a scanned code that has the prefix', async () => {
      const component = await open('/drones/new?code=DABCN0007');

      expect(component.form.controls.code.value).toBe('DABCN0007');
      expect(harness.routeNativeElement!.querySelector<HTMLInputElement>('input#code')!.value).toBe('0007');
    });

    it('keeps a scanned code with another shape as plain text', async () => {
      const component = await open('/drones/new?code=NEW-123');
      const root = harness.routeNativeElement!;

      expect(root.querySelector('.code-prefix')).toBeNull();
      expect(root.querySelector<HTMLInputElement>('input#code')!.value).toBe('NEW-123');
      expect(component.form.controls.code.value).toBe('NEW-123');
    });

    it('warns, without blocking, when the nickname is already used', async () => {
      const component = await open('/drones/new');
      const input = harness.routeNativeElement!.querySelector<HTMLInputElement>('input#nickname')!;

      typeInto(input, 'falcon');

      expect(component.duplicateNickname()).toBeTrue();
      expect(harness.routeNativeElement!.textContent).toContain('Another drone already uses this nickname');
      typeInto(input, 'Hawk');
      expect(component.duplicateNickname()).toBeFalse();
    });

    it('loads the default components of the chosen type and saves the full code', async () => {
      const component = await open('/drones/new');
      const root = harness.routeNativeElement!;
      typeInto(root.querySelector<HTMLInputElement>('input#code')!, '21');
      typeInto(root.querySelector<HTMLInputElement>('input#nickname')!, 'Hawk');

      component.chooseType('Digital');
      http.expectOne('/api/drones/default-components/Digital').flush([{ name: 'Frame', detail: null, quantity: 1 }]);
      harness.detectChanges();
      http.expectOne('/api/drones/component-catalog').flush([]);
      expect(component.components.length).toBe(1);

      component.save();
      const request = http.expectOne((item) => item.method === 'POST' && item.url === '/api/drones');
      expect(request.request.body).toEqual({
        code: 'DABCN0021',
        nickname: 'Hawk',
        type: 'Digital',
        status: 'ToOrder',
        components: [{ name: 'Frame', detail: null, quantity: 1 }]
      });
    });

    it('saves a drone that is not assembled without a nickname', async () => {
      const component = await open('/drones/new', 'DABCN0022');
      const root = harness.routeNativeElement!;
      expect(root.querySelector('#nickname-hint')!.textContent).toContain('once it is assembled');
      component.form.controls.status.setValue('ToAssemble');
      component.chooseType('Analog');
      http.expectOne('/api/drones/default-components/Analog').flush([]);

      component.save();

      const request = http.expectOne((item) => item.method === 'POST' && item.url === '/api/drones');
      expect(request.request.body).toEqual({ code: 'DABCN0022', nickname: null, type: 'Analog', status: 'ToAssemble', components: [] });
    });

    it('asks for the nickname as soon as an assembled status is chosen', async () => {
      const component = await open('/drones/new', 'DABCN0022');
      const root = harness.routeNativeElement!;

      component.form.controls.status.setValue('Assembled');
      harness.detectChanges();
      expect(root.querySelector('#nickname-error')).not.toBeNull();
      typeInto(root.querySelector<HTMLInputElement>('input#nickname')!, '   ');
      expect(component.form.controls.nickname.invalid).toBeTrue();
      typeInto(root.querySelector<HTMLInputElement>('input#nickname')!, 'Hawk');
      expect(component.form.controls.nickname.valid).toBeTrue();

      typeInto(root.querySelector<HTMLInputElement>('input#nickname')!, '');
      component.form.controls.status.setValue('ToAssemble');
      harness.detectChanges();
      expect(component.form.controls.nickname.valid).toBeTrue();
      expect(root.querySelector('#nickname-error')).toBeNull();
    });

    it('accepts other drones without a nickname', async () => {
      const component = await harness.navigateByUrl('/drones/new', DroneFormComponent);
      http.expectOne('/api/drones/next-code').flush({ code: null });
      http.expectOne((request) => request.url === '/api/drones').flush([{ id: 'other', nickname: null }]);

      expect(component.duplicateNickname()).toBeFalse();
    });

    it('does not send anything while the code or type is missing', async () => {
      const component = await open('/drones/new');

      component.save();

      expect(component.form.touched).toBeTrue();
      http.expectNone((item) => item.method === 'POST');
    });
  });

  describe('editing a drone', () => {
    const drone = { id: 'd1', code: 'DABCN0001', nickname: 'Falcon', type: 'Analog', status: 'Shipped' } as DroneDetail;

    it('shows the whole code as editable text and keeps the status', async () => {
      const component = await harness.navigateByUrl('/drones/d1/edit', DroneFormComponent);
      http.expectOne((request) => request.url === '/api/drones').flush([]);
      http.expectOne('/api/drones/d1').flush(drone);
      harness.detectChanges();
      const root = harness.routeNativeElement!;

      expect(root.querySelector('.code-prefix')).toBeNull();
      expect(root.querySelector<HTMLInputElement>('input#code')!.value).toBe('DABCN0001');
      expect(component.form.controls.status.value).toBe('Shipped');
      expect(root.querySelectorAll('select#status option').length).toBe(8);
    });

    it('shows the form only when the drone is loaded, so loading never overwrites a change', async () => {
      await harness.navigateByUrl('/drones/d1/edit', DroneFormComponent);
      http.expectOne((request) => request.url === '/api/drones').flush([]);
      harness.detectChanges();
      expect(harness.routeNativeElement!.querySelector('form')).toBeNull();

      http.expectOne('/api/drones/d1').flush(drone);
      harness.detectChanges();
      expect(harness.routeNativeElement!.querySelector('form')).not.toBeNull();
    });

    it('uses the code as the title of a drone without a nickname', async () => {
      await harness.navigateByUrl('/drones/d1/edit', DroneFormComponent);
      http.expectOne((request) => request.url === '/api/drones').flush([]);
      http.expectOne('/api/drones/d1').flush({ ...drone, nickname: null, status: 'ToOrder' });
      harness.detectChanges();

      expect(harness.routeNativeElement!.querySelector('h1')!.textContent).toContain('DABCN0001');
    });

    it('does not warn about its own nickname', async () => {
      const component = await harness.navigateByUrl('/drones/d1/edit', DroneFormComponent);
      http.expectOne((request) => request.url === '/api/drones').flush([{ id: 'd1', nickname: 'Falcon' }]);
      http.expectOne('/api/drones/d1').flush(drone);
      harness.detectChanges();

      expect(component.duplicateNickname()).toBeFalse();
    });
  });
});
