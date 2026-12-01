import { HttpBackend, HttpXhrBackend } from '@angular/common/http';
import { Injector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { appConfig } from './app.config';

describe('appConfig', () => {
  it('uses the XHR backend so uploads report progress over HTTP/1.1', () => {
    TestBed.configureTestingModule({ providers: appConfig.providers });

    const backend = TestBed.inject(Injector).get(HttpBackend);

    expect(backend).toBeInstanceOf(HttpXhrBackend);
  });
});
