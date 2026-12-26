import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';

import { bffLoginUrl, currentPageLoginUrl } from './bff-login-url';

@Component({ template: '' })
class EmptyPage {}

describe('bffLoginUrl', () => {
  it('carries the return URL as one encoded parameter', () => {
    expect(bffLoginUrl('/attendance/reserve?day=1&room=2')).toBe(
      '/bff/login?returnUrl=%2Fattendance%2Freserve%3Fday%3D1%26room%3D2',
    );
  });
});

describe('currentPageLoginUrl', () => {
  it('returns to the start page before the first navigation, then follows the current page', async () => {
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: '**', component: EmptyPage }])],
    });
    const loginUrl = TestBed.runInInjectionContext(() => currentPageLoginUrl());
    expect(loginUrl()).toBe('/bff/login?returnUrl=%2F');

    await TestBed.inject(Router).navigateByUrl('/unknown?from=mail');
    expect(loginUrl()).toBe('/bff/login?returnUrl=%2Funknown%3Ffrom%3Dmail');

    await TestBed.inject(Router).navigateByUrl('/other');
    expect(loginUrl()).toBe('/bff/login?returnUrl=%2Fother');
  });
});
