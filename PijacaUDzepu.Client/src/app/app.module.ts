import { LOCALE_ID, NgModule } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeRu from '@angular/common/locales/ru';
import localeSrLatn from '@angular/common/locales/sr-Latn';
import { BrowserModule } from '@angular/platform-browser';
import { RouteReuseStrategy } from '@angular/router';
import { HttpClientModule, HTTP_INTERCEPTORS } from '@angular/common/http';

import { IonicModule, IonicRouteStrategy } from '@ionic/angular/lazy';

import { AppComponent } from './app.component';
import { AppRoutingModule } from './app-routing.module';
import { TokenInterceptor } from './interceptors/token.interceptor';
import { SharedModule } from './shared/shared.module';

// Brojevi i iznosi kao u Srbiji: 1.200 din, 1,5 kg (bez ovoga Angular piše 1,200 kao u SAD)
registerLocaleData(localeSrLatn);
registerLocaleData(localeRu);

// Brojevi po jeziku (agenti DK23): en "1.5 kg", ru "1,5 кг", sr "1,5 kg"; LOCALE_ID se čita pri pokretanju,
// zato TranslateService.setLang ponovo učitava aplikaciju kad se jezik promeni
export function localeFromLang(): string {
  let lang: string | null = null;
  try { lang = localStorage.getItem('lang'); } catch { /* bez localStorage: srpski */ }
  return lang === 'en' ? 'en-US' : lang === 'ru' ? 'ru' : 'sr-Latn';
}

@NgModule({
  declarations: [AppComponent],
  imports: [
    BrowserModule,
    HttpClientModule,
    IonicModule.forRoot(),
    AppRoutingModule,
    SharedModule
  ],
  providers: [
    { provide: LOCALE_ID, useFactory: localeFromLang },
    { provide: RouteReuseStrategy, useClass: IonicRouteStrategy },
    { provide: HTTP_INTERCEPTORS, useClass: TokenInterceptor, multi: true }
  ],
  bootstrap: [AppComponent],
})
export class AppModule {}
