import { provideHttpClient, withInterceptors } from '@angular/common/http';
import {
  ApplicationConfig,
  inject,
  provideAppInitializer,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import {
  TitleStrategy,
  provideRouter,
  withComponentInputBinding,
  withInMemoryScrolling,
} from '@angular/router';
import { providePrimeNG } from 'primeng/config';
import { routes } from './app.routes';
import { apiErrorInterceptor } from './core/api/interceptors/api-error.interceptor';
import { I18nService } from './core/i18n/services/i18n.service';
import { TranslatedTitleStrategy } from './core/i18n/services/translated-title-strategy';
import { NexaCartPreset } from './core/theme/nexacart.preset';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(
      routes,
      withComponentInputBinding(),
      withInMemoryScrolling({ scrollPositionRestoration: 'enabled' }),
    ),
    provideHttpClient(withInterceptors([apiErrorInterceptor])),
    providePrimeNG({
      theme: {
        preset: NexaCartPreset,
        options: {
          darkModeSelector: false,
          cssLayer: { name: 'primeng', order: 'reset, primeng' },
        },
      },
    }),
    provideAppInitializer(() => inject(I18nService).initialize()),
    { provide: TitleStrategy, useExisting: TranslatedTitleStrategy },
  ],
};
