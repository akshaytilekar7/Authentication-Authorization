import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { JsonPipe } from '@angular/common';

interface BffClaim { type: string; value: string; }

@Component({
  selector: 'app-root',
  imports: [JsonPipe],
  templateUrl: './app.component.html',
  styleUrl: './app.component.css'
})
export class AppComponent implements OnInit {
  private http = inject(HttpClient);

  checked = false;
  userName?: string;
  result: unknown;
  error?: string;

  // On load: 200 = session cookie is valid, 401 = show the login button.
  ngOnInit() {
    this.http.get<BffClaim[]>('/bff/user').subscribe({
      next: claims => {
        this.userName = claims.find(c => c.type === 'name')?.value;
        this.checked = true;
      },
      error: () => (this.checked = true)
    });
  }

  // Full page navigation (not XHR): the browser follows the redirects to Keycloak and back.
  login() {
    window.location.href = '/bff/login?returnUrl=' + encodeURIComponent(window.location.origin);
  }

  logout() {
    window.location.href = '/bff/logout';
  }

  // Browser -> /bff/api/* (BFF adds the bearer token) -> Demo.Api
  load() {
    this.error = undefined;
    this.http.get('/bff/api/weatherforecast').subscribe({
      next: r => (this.result = r),
      error: e => {
        if (e.status === 401) {
          this.login();
          return;
        }
        this.error = e.message;
      }
    });
  }
}
