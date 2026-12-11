import { Component, Input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { COUNTRIES, Country } from '../core/countries';

@Component({
  selector: 'app-auth',
  standalone: true,
  imports: [FormsModule],
  template: `
    <div class="auth-shell">
      <div class="auth-left">
        <div class="auth-brand">
          
        </div>

        <div class="auth-header">
          <img src="/tc-logo.png" alt="Trading Club" class="onboard-logo" />
          <h1>{{ mode() === 'signin' ? 'Welcome back' : 'Create your account' }}</h1>
          <p>{{ mode() === 'signin' ? 'Sign in to your XMP Club desk' : 'Sign up for XMP Club' }}</p>
        </div>

        @if (allowSignup) {
          <div class="mode-tabs">
            <button
              type="button"
              [class.active]="mode() === 'signin'"
              (click)="mode.set('signin'); errorMsg.set(''); successMsg.set('')"
            >
              Sign in
            </button>
            <button
              type="button"
              [class.active]="mode() === 'signup'"
              (click)="mode.set('signup'); errorMsg.set(''); successMsg.set('')"
            >
              Create account
            </button>
          </div>
        }

        <button type="button" class="google-btn" (click)="onGoogle()">
          <svg width="16" height="16" viewBox="0 0 24 24" aria-hidden="true">
            <path fill="#4285F4" d="M23.745 12.27c0-.7-.06-1.4-.19-2.07H12v4.51h6.6c-.29 1.52-1.14 2.82-2.4 3.68v3.05h3.88c2.27-2.09 3.665-5.17 3.665-9.17Z"/>
            <path fill="#34A853" d="M12 24c3.3 0 6.08-1.09 8.1-2.96l-3.88-3.05c-1.1.74-2.51 1.18-4.22 1.18-3.24 0-5.99-2.19-6.97-5.14H1.02v3.14C3.03 21.15 7.21 24 12 24Z"/>
            <path fill="#FBBC05" d="M5.03 14.03c-.25-.74-.39-1.54-.39-2.36s.14-1.62.39-2.36V6.17H1.02C.37 7.47 0 8.93 0 10.67s.37 3.2 1.02 4.5l4.01-3.14Z"/>
            <path fill="#EA4335" d="M12 4.75c1.8 0 3.41.62 4.68 1.83l3.51-3.51C18.07 1.19 15.3 0 12 0 7.21 0 3.03 2.85 1.02 6.83l4.01 3.14c.98-2.95 3.73-5.22 6.97-5.22Z"/>
          </svg>
          Continue with Google
        </button>

        <button type="button" class="google-btn" style="margin-top: 8px;" (click)="onApple()">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true">
            <path d="M16.365 1.43c0 1.14-.493 2.27-1.177 3.08-.744.9-1.99 1.57-2.987 1.57-.12 0-.23-.02-.3-.03-.01-.06-.04-.22-.04-.39 0-1.15.572-2.27 1.206-2.98.804-.94 2.142-1.64 3.248-1.68.03.13.05.28.05.43zm4.565 15.71c-.03.07-.463 1.58-1.518 3.12-.945 1.34-1.94 2.71-3.43 2.71-1.517 0-1.9-.88-3.63-.88-1.698 0-2.302.91-3.67.91-1.377 0-2.332-1.26-3.428-2.8-1.287-1.82-2.323-4.63-2.323-7.28 0-4.28 2.797-6.55 5.552-6.55 1.448 0 2.675.95 3.6.95.865 0 2.222-1.01 3.902-1.01.613 0 2.886.06 4.374 2.19-.13.09-2.383 1.37-2.383 4.19 0 3.26 2.854 4.42 2.955 4.45z"/>
          </svg>
          Continue with Apple
        </button>

        <div class="divider"><span>OR</span></div>

        <form (ngSubmit)="onSubmit()" class="auth-form">
          @if (mode() === 'signup') {
            <input
              type="text"
              placeholder="Your name"
              [(ngModel)]="fullName"
              name="fullName"
              maxlength="80"
              required
            />
          }

          <input
            type="email"
            placeholder="demo&#64;xmpclub.ai"
            [(ngModel)]="email"
            name="email"
            maxlength="254"
            required
          />

          @if (mode() === 'signup') {
            <div class="two-col">
              <select [(ngModel)]="selectedCountryCode" name="country" class="country-select">
                @for (c of countries; track c.code) {
                  <option [value]="c.code">{{ c.name }} ({{ c.dial }})</option>
                }
              </select>

              <div class="phone-wrap">
                <span class="dial-code">{{ selectedCountry.dial }}</span>
                <input
                  type="tel"
                  inputmode="numeric"
                  placeholder="Phone number"
                  [(ngModel)]="phoneNumber"
                  name="phoneNumber"
                  maxlength="15"
                />
              </div>
            </div>
          }

          <div class="pw-wrap">
            <input
              [type]="showPassword() ? 'text' : 'password'"
              placeholder="Password"
              [(ngModel)]="password"
              name="password"
              minlength="10"
              maxlength="128"
              required
            />
            <button type="button" class="eye-btn" (click)="showPassword.set(!showPassword())">
              {{ showPassword() ? 'Hide' : 'Show' }}
            </button>
          </div>

          @if (mode() === 'signup') {
            <input
              [type]="showPassword() ? 'text' : 'password'"
              placeholder="Confirm password"
              [(ngModel)]="confirmPassword"
              name="confirmPassword"
              required
            />
            <div class="pw-strength">
              <div class="bars">
                <span [class.filled]="password.length >= 4"></span>
                <span [class.filled]="password.length >= 8"></span>
                <span [class.filled]="password.length >= 12"></span>
                <span [class.filled]="password.length >= 16"></span>
              </div>
              <span class="pw-hint">{{ password.length >= 12 ? 'Good' : 'At least 12 characters' }}</span>
            </div>
          }

          @if (mode() === 'signin') {
            <div class="signin-opts">
              <label class="checkbox">
                <input type="checkbox" [(ngModel)]="keepSignedIn" name="keepSignedIn" />
                <span>Keep me signed in</span>
              </label>
              <a href="javascript:void(0)" class="forgot">Forgot your password?</a>
            </div>
          }

          @if (errorMsg()) {
            <div class="error-box">{{ errorMsg() }}</div>
          }

          @if (successMsg()) {
            <div class="success-box">{{ successMsg() }}</div>
          }

          <button type="submit" class="submit-btn" [disabled]="loading()">
            {{ loading() ? 'Please wait...' : mode() === 'signin' ? 'Sign in' : 'Create account' }}
          </button>
        </form>
      </div>

      <div class="auth-right">
        @if (mode() === 'signup') {
          <div class="onboard-wrap">
            <div class="onboard-head">
              <img src="/tc-logo.png" alt="Trading Club" class="onboard-logo" />
              <h2>Get started with us</h2>
              <p>Complete these easy steps to register your account.</p>
            </div>
            <div class="steps-list">
              <div class="step-item">
                <span class="step-dot"></span>
                <div class="step-card">
                  <div class="step-title">Sign up your account</div>
                  <div class="step-sub">Enter your details to register your account.</div>
                </div>
              </div>
              <div class="step-item">
                <span class="step-dot"></span>
                <div class="step-card">
                  <div class="step-title">Set up your desk</div>
                  <div class="step-sub">Configure your trading preferences and alerts.</div>
                </div>
              </div>
              <div class="step-item">
                <span class="step-dot"></span>
                <div class="step-card">
                  <div class="step-title">Start trading with Trading Club</div>
                  <div class="step-sub">Access signals, journal, and market intelligence.</div>
                </div>
              </div>
            </div>
          </div>
        } @else {
          <div></div>

          <div class="slide-copy">
            <h2>{{ slide() === 0 ? 'Know why you took every trade.' : 'Precision levels, zero guesswork.' }}</h2>
            <p>
              {{
                slide() === 0
                  ? 'Record your setups, spot recurring patterns, and fix costly habits before they drain your account.'
                  : 'Clear entries, targets, and technical bias across major pairs updated live throughout every session.'
              }}
            </p>
            <div class="slide-controls">
              <div class="dots">
               
              </div>
              <div class="arrows">
                <button type="button" (click)="slide.set(slide() === 0 ? 1 : 0)">&lsaquo;</button>
                <button type="button" (click)="slide.set(slide() === 0 ? 1 : 0)">&rsaquo;</button>
              </div>
            </div>
          </div>
        }
      </div>
    </div>
  `,
  styles: [`
    .auth-shell { display: flex; flex-direction: column; min-height: 100vh; min-height: 100dvh; background: #090a0f; color: #f1f5f9; }
    .auth-left { flex: 1 1 auto; padding: calc(24px + var(--safe-top)) 20px calc(24px + var(--safe-bottom)); display: flex; flex-direction: column; justify-content: flex-start; overflow-y: auto; background: #000000; border-right: none; }
    .auth-left > * { width: 100%; max-width: 400px; margin-left: auto; margin-right: auto; }
    .auth-brand { font-weight: 800; font-size: 18px; letter-spacing: 0.06em; margin-bottom: 24px; }
    .brand-x { color: #7c5cff; }
    .brand-sub { display: block; font-size: 9px; color: #64748b; letter-spacing: 0.22em; margin-top: 2px; }
    .auth-header { text-align: center; }
    .auth-header h1 { margin: 0; font-size: clamp(20px, 4vw, 22px); font-weight: 700; }
    .auth-header p { margin: 4px 0 18px; font-size: clamp(12px, 3vw, 13px); color: #94a3b8; }
    .mode-tabs { display: grid; grid-template-columns: 1fr 1fr; background: #141622; padding: 4px; border-radius: 6px; margin-bottom: 14px; }
    .mode-tabs button { background: transparent; border: none; color: #94a3b8; padding: 10px 8px; border-radius: 4px; font-size: 12px; font-weight: 600; cursor: pointer; min-height: 40px; }
    .mode-tabs button.active { background: #23263a; color: #fff; }
    .google-btn { width: 100%; min-height: 44px; padding: 10px; border-radius: 6px; border: none; background: #141622; color: #f1f5f9; font-size: 13px; font-weight: 500; cursor: pointer; display: flex; align-items: center; justify-content: center; gap: 8px; }
    .g-icon { font-weight: 800; color: #60a5fa; }
    .divider { display: flex; align-items: center; margin: 16px 0; color: #64748b; font-size: 11px; }
    .divider::before, .divider::after { content: ''; flex: 1; height: 1px; background: #1e2235; }
    .divider span { padding: 0 10px; }
    .auth-form { display: flex; flex-direction: column; gap: 12px; }
    .auth-form input[type="text"], .auth-form input[type="email"], .auth-form input[type="password"] {
      width: 100%; height: 42px; padding: 0 12px; border-radius: 6px; border: none; background: #141622; color: #f1f5f9; font-size: 13px; outline: none;
    }
    .auth-form input:focus, .country-select:focus, .phone-wrap:focus-within { box-shadow: 0 0 0 2px rgba(124, 92, 255, 0.55); }
    .two-col { display: grid; grid-template-columns: 1fr; gap: 10px; }
    .country-select { width: 100%; height: 42px; padding: 0 8px; border-radius: 6px; border: none; background: #141622; color: #f1f5f9; font-size: 13px; outline: none; cursor: pointer; min-width: 0; text-overflow: ellipsis; }
    .country-select option { background: #141622; color: #f1f5f9; }
    .phone-wrap { display: flex; align-items: stretch; height: 42px; background: #141622; border-radius: 6px; overflow: hidden; min-width: 0; }
    .phone-wrap .dial-code { display: flex; align-items: center; padding: 0 8px; font-size: 13px; color: #94a3b8; border-right: 1px solid #262a40; white-space: nowrap; }
    .phone-wrap input { flex: 1; height: 100%; padding: 0 8px; border: none; background: transparent; color: #f1f5f9; font-size: 13px; outline: none; width: 100%; min-width: 0; }
    .pw-wrap { position: relative; }
    .pw-wrap input { padding-right: 54px; }
    .eye-btn { position: absolute; right: 4px; top: 50%; transform: translateY(-50%); background: none; border: none; color: #94a3b8; font-size: 11px; cursor: pointer; height: 34px; padding: 0 8px; }
    .pw-strength { display: flex; align-items: center; justify-content: space-between; font-size: 11px; color: #94a3b8; }
    .bars { display: flex; gap: 4px; flex: 1; margin-right: 10px; }
    .bars span { height: 3px; flex: 1; background: #1e2235; border-radius: 2px; }
    .bars span.filled { background: #34d399; }
    .signin-opts { display: flex; align-items: center; justify-content: space-between; font-size: 12px; color: #94a3b8; }
    .checkbox { display: flex; align-items: center; gap: 6px; cursor: pointer; }
    .forgot { color: #94a3b8; text-decoration: underline; }
    .error-box { background: rgba(244, 63, 94, 0.12); border: 1px solid rgba(244, 63, 94, 0.35); color: #fda4af; padding: 8px 10px; border-radius: 8px; font-size: 12px; }
    .success-box { background: rgba(52, 211, 153, 0.12); border: 1px solid rgba(52, 211, 153, 0.35); color: #6ee7b7; padding: 8px 10px; border-radius: 8px; font-size: 12px; }
    .submit-btn { margin-top: 4px; min-height: 46px; padding: 11px; border-radius: 6px; border: none; background: #7c5cff; color: #fff; font-size: 13px; font-weight: 600; cursor: pointer; }
    .submit-btn:disabled { opacity: 0.6; cursor: not-allowed; }
    .auth-right { flex: 1 1 50%; display: none; flex-direction: column; justify-content: space-between; padding: 48px; background: linear-gradient(rgba(8, 9, 14, 0.35), rgba(8, 9, 14, 0.55)), url('/auth-bg.jpg') center/cover no-repeat; }
    @media (min-width: 900px) { .auth-right { display: flex; } }
    .preview-card { max-width: 360px; margin: 40px auto 0; background: rgba(20, 22, 34, 0.85); border: 1px solid #262a40; border-radius: 14px; padding: 18px; }
    .preview-top { display: flex; align-items: center; gap: 10px; margin-bottom: 10px; }
    .gain { margin-left: auto; color: #34d399; font-weight: 700; font-size: 13px; }
    .preview-tags { display: flex; gap: 6px; margin-bottom: 10px; }
    .preview-body { margin: 0; font-size: 12px; color: #94a3b8; line-height: 1.5; }
    .levels { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; }
    .level-box { background: #141622; padding: 10px; border-radius: 8px; }
    .level-box span { display: block; font-size: 10px; color: #64748b; }
    .slide-copy h2 { margin: 10px 0 6px; font-size: clamp(20px, 2.6vw, 26px); }
    .slide-copy p { margin: 0; max-width: 440px; font-size: clamp(12px, 1.6vw, 13px); color: #94a3b8; line-height: 1.5; }
    .slide-controls { display: flex; align-items: center; justify-content: space-between; margin-top: 20px; }
    .dots { display: flex; gap: 6px; }
    .dots span { width: 16px; height: 4px; border-radius: 2px; background: #262a40; cursor: pointer; }
    .dots span.active { background: #38bdf8; width: 24px; }
    .arrows { display: flex; gap: 8px; }
    .arrows button { width: 30px; height: 30px; border-radius: 50%; border: none; background: #141622; color: #f1f5f9; cursor: pointer; }
    .onboard-wrap { margin: auto 0; max-width: 420px; width: 100%; align-self: center; }
    .onboard-head { text-align: center; margin-bottom: 28px; }
    .onboard-logo { width: 28px; height: 28px; object-fit: contain; margin: 0 auto 10px; display: block; filter: invert(1); }
    .onboard-head h2 { margin: 0 0 6px; font-size: clamp(20px, 2.6vw, 26px); font-weight: 700; }
    .onboard-head p { margin: 0; font-size: 13px; color: #94a3b8; }
    .steps-list { display: flex; flex-direction: column; gap: 16px; position: relative; padding-left: 22px; }
    .steps-list::before { content: ''; position: absolute; left: 6px; top: 18px; bottom: 18px; width: 1px; background: #262a40; }
    .step-item { position: relative; display: flex; align-items: center; }
    .step-dot { position: absolute; left: -22px; width: 13px; height: 13px; border-radius: 50%; background: #0c0d14; border: 2px solid #475569; }
    .step-card { width: 100%; background: rgba(20, 22, 34, 0.85); border-radius: 8px; padding: 16px 18px; }
    .step-title { font-size: 14px; font-weight: 600; color: #f1f5f9; margin-bottom: 4px; }
    .step-sub { font-size: 12px; color: #64748b; }
    .pill { padding: 2px 8px; border-radius: 6px; font-size: 11px; font-weight: 600; }
    .pill.info { background: rgba(56, 189, 248, 0.15); color: #7dd3fc; }
    .pill.success { background: rgba(52, 211, 153, 0.15); color: #6ee7b7; }
    .pill.danger { background: rgba(244, 63, 94, 0.15); color: #fda4af; }
    .pill.muted { background: #1e2235; color: #94a3b8; }

    /* ---- Responsive ---- */
    @media (min-width: 480px) {
      .two-col { grid-template-columns: 1fr 1fr; }
    }
    @media (min-width: 600px) {
      .auth-left { padding: calc(32px + var(--safe-top)) 32px calc(32px + var(--safe-bottom)); }
    }
    @media (min-width: 900px) {
      .auth-shell { flex-direction: row; }
      .auth-left { flex: 1 1 50%; padding: 36px 48px; justify-content: center; border-right: 1px solid #1e2235; }
      .auth-left > * { max-width: 420px; }
      .auth-right { display: flex; }
      .two-col { grid-template-columns: 1fr 1fr; }
    }
    @media (min-width: 900px) and (max-width: 1099px) {
      .auth-right { padding: 32px; }
    }
    @media (max-width: 359px) {
      .auth-shell { font-size: 14px; }
      .auth-left { padding-left: 16px; padding-right: 16px; }
    }
    @media (max-height: 760px) {
      .auth-left { justify-content: flex-start; }
    }
  `],
})
export class AuthComponent {
  @Input() allowSignup = true;
  mode = signal<'signin' | 'signup'>('signin');
  slide = signal<0 | 1>(0);
  showPassword = signal(false);
  loading = signal(false);
  errorMsg = signal('');
  successMsg = signal('');

  fullName = '';
  email = '';
  countries = COUNTRIES;
  selectedCountryCode = 'US';
  phoneNumber = '';
  password = '';
  confirmPassword = '';
  keepSignedIn = true;

  private readonly commonPasswords = new Set([
    'password1234',
    '123456789012',
    'qwertyuiopas',
    'letmein12345',
    'admin1234567',
  ]);

  get selectedCountry(): Country {
    return this.countries.find((c) => c.code === this.selectedCountryCode) ?? this.countries[0];
  }

  constructor(private auth: AuthService, private router: Router) { }

  onGoogle() {
    this.errorMsg.set('Google OAuth requires client ID configuration.');
  }

  onApple() {
    this.errorMsg.set('Apple Sign-In requires client ID configuration.');
  }

  onSubmit() {
    this.errorMsg.set('');
    this.successMsg.set('');

    if (this.mode() === 'signup' && !this.validateSignup()) {
      return;
    }

    this.loading.set(true);

    if (this.mode() === 'signup') {
      if (this.password.length < 12 || this.password.length > 128) {
        this.loading.set(false);
        this.errorMsg.set('Password must be between 12 and 128 characters.');
        return;
      }
      if (this.commonPasswords.has(this.password.trim().toLowerCase())) {
        this.loading.set(false);
        this.errorMsg.set('Please choose a less common password.');
        return;
      }
      if (this.password !== this.confirmPassword) {
        this.loading.set(false);
        this.errorMsg.set('Passwords do not match.');
        return;
      }
      const digits = this.phoneNumber.replace(/\D/g, '');
      this.auth
        .register({
          fullName: this.fullName.trim(),
          email: this.email.trim(),
          country: this.selectedCountry.name,
          phoneNumber: digits ? `${this.selectedCountry.dial}${digits}` : undefined,
          password: this.password,
        })
        .subscribe({
          next: () => {
            this.loading.set(false);
            this.successMsg.set('Account created. Please sign in with your credentials.');
            this.password = '';
            this.fullName = '';
            this.phoneNumber = '';
            this.selectedCountryCode = 'US';
            this.mode.set('signin');
          },
          error: (err) => {
            this.loading.set(false);
            this.errorMsg.set(err?.error?.error || 'Registration failed.');
          },
        });
    } else {
      this.auth
        .login({
          email: this.email,
          password: this.password,
          keepSignedIn: this.keepSignedIn,
        })
        .subscribe({
          next: () => {
            this.loading.set(false);
            this.router.navigate(['/dashboard']);
          },
          error: () => {
            this.loading.set(false);
            this.errorMsg.set('Invalid email or password.');
          },
        });
    }
  }

  private validateSignup(): boolean {
    const name = this.fullName.trim();
    if (!name) {
      this.errorMsg.set('Please enter your name.');
      return false;
    }
    if (name.length > 80) {
      this.errorMsg.set('Name must be 80 characters or fewer.');
      return false;
    }

    const email = this.email.trim();
    if (!/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email)) {
      this.errorMsg.set('Please enter a valid email address.');
      return false;
    }

    if (this.password.length < 10) {
      this.errorMsg.set('Password must be at least 10 characters.');
      return false;
    }
    if (this.password.length > 128) {
      this.errorMsg.set('Password must be 128 characters or fewer.');
      return false;
    }

    const digits = this.phoneNumber.replace(/\D/g, '');
    if (digits) {
      const dialDigits = this.selectedCountry.dial.replace(/\D/g, '').length;
      if (digits.length < 6) {
        this.errorMsg.set('Please enter a valid phone number.');
        return false;
      }
      if (dialDigits + digits.length > 15) {
        this.errorMsg.set('Phone number is too long for the selected country.');
        return false;
      }
    }

    return true;
  }
}
