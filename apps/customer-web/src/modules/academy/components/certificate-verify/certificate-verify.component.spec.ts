import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AcademyApiClient } from '../../api/academy-api.client';
import { AcademyCertificateVerifyComponent } from './certificate-verify.component';

describe('AcademyCertificateVerifyComponent', () => {
  let api: jasmine.SpyObj<AcademyApiClient>;

  beforeEach(() => {
    api = jasmine.createSpyObj<AcademyApiClient>('AcademyApiClient', ['getCertificateByCode']);
  });

  function create() {
    TestBed.configureTestingModule({
      imports: [AcademyCertificateVerifyComponent],
      providers: [
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: of(convertToParamMap({ code: 'ABC123' })) } },
        { provide: AcademyApiClient, useValue: api },
      ],
    });
    const fixture = TestBed.createComponent(AcademyCertificateVerifyComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('shows the certificate details and switches to Spanish', () => {
    api.getCertificateByCode.and.returnValue(of({ courseTitle: 'Inversión y rentas', issuedAtUtc: '2026-05-04T12:00:00Z', initials: 'JA' }));
    const fixture = create();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('Inversión y rentas');
    expect(root.textContent).toContain('JA');

    const es = Array.from(root.querySelectorAll('button')).find((button) => button.textContent?.trim() === 'ES');
    es?.click();
    fixture.detectChanges();
    expect(root.textContent).toContain('Verificación de certificado');
  });

  it('shows not found for an unknown code', () => {
    api.getCertificateByCode.and.returnValue(throwError(() => new HttpErrorResponse({ status: 404 })));
    const fixture = create();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Certificate not found');
  });
});
