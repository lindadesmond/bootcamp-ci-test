import { mergeApplicationConfig } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { App } from './app/app';
import { appConfig } from './app/app.config';
import { API_URL } from './app/data/api-url';
import { loadConfig } from './app/data/config';

// First the settings, then the portal
loadConfig()
  .then(({ apiUrl }) =>
    bootstrapApplication(App, mergeApplicationConfig(appConfig, {
      providers: [{ provide: API_URL, useValue: apiUrl }],
    })))
  .catch((error: unknown) => {
    console.error(error);
    // No Angular, so no component: say it with plain JavaScript
    const text = document.createElement('p');
    text.setAttribute('role', 'alert');
    text.textContent = 'The payroll portal cannot start. Tell the IT desk.';
    document.body.replaceChildren(text);
  });
