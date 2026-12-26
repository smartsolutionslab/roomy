import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import { LatestLoad, latestLoad } from './latest-load';

function create() {
  const responses: { request: string; response: Subject<string> }[] = [];
  const load: LatestLoad<string, string> = TestBed.runInInjectionContext(() =>
    latestLoad((request: string) => {
      const response = new Subject<string>();
      responses.push({ request, response });
      return response;
    }),
  );
  return { load, responses };
}

describe('latestLoad', () => {
  it('is loading until the response arrives', () => {
    const { load, responses } = create();
    expect(load.loading()).toBe(false);

    load.load('june');
    expect(load.loading()).toBe(true);
    expect(load.value()).toBeNull();

    responses[0].response.next('june figures');
    expect(load.loading()).toBe(false);
    expect(load.value()).toBe('june figures');
  });

  it('cancels the running load when the next one starts', () => {
    const { load, responses } = create();
    load.load('june');
    load.load('july');

    expect(responses[0].response.observed).toBe(false);
    responses[1].response.next('july figures');
    responses[0].response.next('june figures');

    expect(load.value()).toBe('july figures');
  });

  it('drops the value of the previous request at once', () => {
    const { load, responses } = create();
    load.load('june');
    responses[0].response.next('june figures');

    load.load('july');

    expect(load.value()).toBeNull();
  });

  it('reports a failure and still runs the next load', () => {
    const { load, responses } = create();
    const offline = new Error('offline');
    load.load('june');
    responses[0].response.error(offline);

    expect(load.failure()).toBe(offline);
    expect(load.loading()).toBe(false);

    load.load('july');
    expect(load.failure()).toBeNull();
    responses[1].response.next('july figures');
    expect(load.value()).toBe('july figures');
  });

  it('repeats the last request on reload and keeps the value until it is answered', () => {
    const { load, responses } = create();
    load.load('june');
    responses[0].response.next('june figures');

    load.reload();

    expect(responses.map((sent) => sent.request)).toEqual(['june', 'june']);
    expect(load.value()).toBe('june figures');
    responses[1].response.next('newer figures');
    expect(load.value()).toBe('newer figures');
  });

  it('drops the value when a reload fails', () => {
    const { load, responses } = create();
    load.load('june');
    responses[0].response.next('june figures');

    load.reload();
    responses[1].response.error(new Error('offline'));

    expect(load.value()).toBeNull();
  });

  it('cancels and empties itself when there is nothing to load', () => {
    const { load, responses } = create();
    load.load('june');

    load.load(null);
    expect(responses[0].response.observed).toBe(false);
    expect(load.loading()).toBe(false);

    load.reload();
    expect(responses.length).toBe(1);
  });

  it('cancels the running load when its owner is destroyed', () => {
    const { load, responses } = create();
    load.load('june');

    TestBed.resetTestingModule();

    expect(responses[0].response.observed).toBe(false);
  });
});
