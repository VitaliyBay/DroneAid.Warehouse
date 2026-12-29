import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';

import { DroneService } from './drone.service';

describe('DroneService', () => {
  let service: DroneService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DroneService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('list', () => {
    it('sends no query for empty filters', () => {
      service.list().subscribe();
      const request = http.expectOne((item) => item.url === '/api/drones');
      expect(request.request.params.keys()).toEqual([]);
      request.flush([]);
    });

    it('sends the trimmed search, status and type', () => {
      service.list({ search: '  falcon ', status: 'InTesting', type: 'Digital' }).subscribe();
      const request = http.expectOne((item) => item.url === '/api/drones');
      expect(request.request.params.get('search')).toBe('falcon');
      expect(request.request.params.get('status')).toBe('InTesting');
      expect(request.request.params.get('type')).toBe('Digital');
      request.flush([]);
    });

    it('leaves out a blank search and empty filters', () => {
      service.list({ search: '   ', status: '', type: '' }).subscribe();
      const request = http.expectOne((item) => item.url === '/api/drones');
      expect(request.request.params.keys()).toEqual([]);
      request.flush([]);
    });
  });

  it('reads the summary, default components and component catalog', () => {
    service.summary().subscribe();
    http.expectOne('/api/drones/summary').flush({});
    service.defaultComponents('Digital').subscribe();
    http.expectOne('/api/drones/default-components/Digital').flush([]);
    service.componentCatalog().subscribe();
    http.expectOne('/api/drones/component-catalog').flush([]);
    service.nextCode().subscribe();
    http.expectOne('/api/drones/next-code').flush({ code: 'DABCN0001' });
  });

  it('gets a drone by id and by code (the code is encoded)', () => {
    service.get('abc').subscribe();
    expect(http.expectOne('/api/drones/abc').request.method).toBe('GET');
    service.getByCode('DABCN 0021/x').subscribe();
    http.expectOne('/api/drones/by-code/DABCN%200021%2Fx').flush({});
  });

  it('creates a drone with its components in one request', () => {
    const identity = { code: 'DABCN0021', nickname: 'Falcon', type: 'Digital' as const, status: 'ToOrder' as const };
    const components = [{ name: 'Frame', detail: null, quantity: 1 }];
    service.create(identity, components).subscribe();
    const request = http.expectOne('/api/drones');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ ...identity, components });
    request.flush({});
  });

  it('updates the identity and replaces the components', () => {
    const identity = { code: 'DABCN0021', nickname: 'Falcon', type: 'Analog' as const, status: 'Shipped' as const };
    service.update('abc', identity).subscribe();
    const update = http.expectOne('/api/drones/abc');
    expect(update.request.method).toBe('PUT');
    expect(update.request.body).toEqual(identity);
    update.flush({});

    service.replaceComponents('abc', [{ name: 'Motor', detail: 'x', quantity: 4 }]).subscribe();
    const replace = http.expectOne('/api/drones/abc/components');
    expect(replace.request.method).toBe('PUT');
    expect(replace.request.body).toEqual({ components: [{ name: 'Motor', detail: 'x', quantity: 4 }] });
    replace.flush({});
  });

  it('adds and updates issues', () => {
    const issue = { title: 'Noise', description: null, componentName: 'Motor', status: 'Open' as const };
    service.addIssue('abc', issue).subscribe();
    const add = http.expectOne('/api/drones/abc/issues');
    expect(add.request.method).toBe('POST');
    expect(add.request.body).toEqual(issue);
    add.flush({});

    service.updateIssue('abc', 'i1', { ...issue, status: 'Resolved' }).subscribe();
    const update = http.expectOne('/api/drones/abc/issues/i1');
    expect(update.request.method).toBe('PUT');
    expect(update.request.body.status).toBe('Resolved');
    update.flush({});
  });

  it('adds, updates and removes videos', () => {
    const video = { url: 'https://example.com/a', label: 'First', testedOn: null };
    service.addVideo('abc', video).subscribe();
    const add = http.expectOne('/api/drones/abc/videos');
    expect(add.request.method).toBe('POST');
    expect(add.request.body).toEqual(video);
    add.flush({});

    service.updateVideo('abc', 'v1', { ...video, label: 'Second' }).subscribe();
    const update = http.expectOne('/api/drones/abc/videos/v1');
    expect(update.request.method).toBe('PUT');
    expect(update.request.body.label).toBe('Second');
    update.flush({});

    service.removeVideo('abc', 'v1').subscribe();
    const remove = http.expectOne('/api/drones/abc/videos/v1');
    expect(remove.request.method).toBe('DELETE');
    remove.flush({});
  });
});
