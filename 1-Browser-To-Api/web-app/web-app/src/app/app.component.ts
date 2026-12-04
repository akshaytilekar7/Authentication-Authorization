import { Component, OnInit, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { OidcSecurityService } from 'angular-auth-oidc-client';

@Component({
  selector: 'app-root',
  templateUrl: './app.component.html',
  standalone: false,
  styleUrl: './app.component.css'
})
export class AppComponent implements OnInit {
  private readonly oidc = inject(OidcSecurityService);
  private readonly http = inject(HttpClient);

  isAuthenticated = false;
  userData: unknown = null;
  accessToken = '';
  apiResult = '';
  lastCaseId = '';

  ngOnInit(): void {
    // Handles the redirect back from Keycloak (?code=...&state=...) and restores the session.
    this.oidc.checkAuth().subscribe(({ isAuthenticated, userData, accessToken }) => {
      this.isAuthenticated = isAuthenticated;
      this.userData = userData;
      this.accessToken = accessToken;
    });
  }

  login(): void {
    this.oidc.authorize();
  }

  logout(): void {
    this.oidc.logoff().subscribe();
  }

  callApi(path: string): void {
    this.http.get(`http://localhost:5169/${path}`).subscribe({
      next: (res) => (this.apiResult = `200 ${path}\n` + JSON.stringify(res, null, 2)),
      error: (err) => (this.apiResult = `HTTP ${err.status} ${path}`)
    });
  }

  createCase(title: string): void {
    this.http.post<{ id: string }>('http://localhost:5169/cases', { title }).subscribe({
      next: (res) => {
        this.lastCaseId = res.id;
        this.apiResult = `201 POST /cases\n` + JSON.stringify(res, null, 2);
      },
      error: (err) => (this.apiResult = `HTTP ${err.status} POST /cases`)
    });
  }
}
