import { provideHttpClient, withXhr } from '@angular/common/http';
import { type ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    // XHR reports real upload progress over HTTP/1.1. The fetch backend streams the upload body
    // to report progress, and Chrome refuses streamed bodies without HTTP/2.
    // See docs/adr/0031-xhr-http-backend-for-upload-progress.md.
    provideHttpClient(withXhr()),
  ],
};
