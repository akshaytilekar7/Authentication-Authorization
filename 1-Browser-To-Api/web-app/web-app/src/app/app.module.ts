import { NgModule } from '@angular/core';
import { BrowserModule } from '@angular/platform-browser';

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { AuthModule, authInterceptor } from 'angular-auth-oidc-client';

import { AppRoutingModule } from './app-routing.module';
import { AppComponent } from './app.component';

@NgModule({
  declarations: [
    AppComponent
  ],
  imports: [
    BrowserModule,
    AppRoutingModule,
    AuthModule.forRoot({
      config: {
        authority: 'http://localhost:8180/realms/ecommerce',
        clientId: 'web-client',
        redirectUrl: window.location.origin,
        postLogoutRedirectUri: window.location.origin,
        responseType: 'code',
        scope: 'openid case.read case.write',
        silentRenew: true,
        useRefreshToken: true,
        renewTimeBeforeTokenExpiresInSeconds: 30,
        ignoreNonceAfterRefresh: true,
        triggerAuthorizationResultEvent: true,
        secureRoutes: ['http://localhost:5169']
      }
    })
  ],
  providers: [provideHttpClient(withInterceptors([authInterceptor()]))],
  bootstrap: [AppComponent]
})
export class AppModule { }
