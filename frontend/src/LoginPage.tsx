import { useEffect, useRef, useState } from 'react';
import { api, ApiError, WAKE_HINT } from './api';
import type { User } from './types';
import { BirdMark } from './components';

type Mode = 'signin' | 'signup' | 'forgot' | 'reset';

/* Minimal typing for the Google Identity Services global. */
interface GoogleIdApi {
  initialize: (config: {
    client_id: string;
    callback: (response: { credential: string }) => void;
  }) => void;
  renderButton: (element: HTMLElement, options: Record<string, unknown>) => void;
}
function googleIdApi(): GoogleIdApi | undefined {
  return (window as unknown as { google?: { accounts: { id: GoogleIdApi } } }).google?.accounts.id;
}

const GOOGLE_CLIENT_ID: string | undefined = import.meta.env.VITE_GOOGLE_CLIENT_ID;
const EMAIL_RE = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;
const HANDLE_RE = /^[A-Za-z0-9_]{3,15}$/;

export default function LoginPage({
  onSignedIn,
}: {
  onSignedIn: (user: User, token: string) => void;
}) {
  const [resetParams] = useState(() => {
    const params = new URLSearchParams(window.location.search);
    const token = params.get('resetToken');
    const email = params.get('email');
    return token && email ? { token, email } : null;
  });
  const [mode, setMode] = useState<Mode>(resetParams ? 'reset' : 'signin');

  const [email, setEmail] = useState('demo@chirp.io');
  const [password, setPassword] = useState('demo1234');
  const [name, setName] = useState('');
  const [handle, setHandle] = useState('');
  const [signupEmail, setSignupEmail] = useState('');
  const [signupPassword, setSignupPassword] = useState('');
  const [signupConfirmPassword, setSignupConfirmPassword] = useState('');
  const [forgotEmail, setForgotEmail] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');

  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [error, setError] = useState<string | null>(null);
  const [success, setSuccess] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [googleBusy, setGoogleBusy] = useState(false);
  const [googleReady, setGoogleReady] = useState(false);

  const googleButtonRef = useRef<HTMLDivElement>(null);
  const onSignedInRef = useRef(onSignedIn);
  onSignedInRef.current = onSignedIn;

  function switchMode(next: Mode) {
    setMode(next);
    setError(null);
    setSuccess(null);
    setFieldErrors({});
  }

  function serverError(err: unknown, fallback: string): string {
    if (err instanceof ApiError && err.status === 401) return fallback;
    return err instanceof Error ? err.message : fallback;
  }

  /* ----- Google Identity Services ----- */
  useEffect(() => {
    if (mode !== 'signin' || !GOOGLE_CLIENT_ID) return;
    let cancelled = false;

    const render = () => {
      const idApi = googleIdApi();
      if (cancelled || !idApi || !googleButtonRef.current) return;
      idApi.initialize({
        client_id: GOOGLE_CLIENT_ID,
        callback: (response) => {
          setGoogleBusy(true);
          setError(null);
          api
            .googleLogin(response.credential)
            .then((result) => onSignedInRef.current(result.user, result.token))
            .catch((err: unknown) =>
              setError(serverError(err, 'Google sign-in was rejected by the server. Please try again.')),
            )
            .finally(() => setGoogleBusy(false));
        },
      });
      googleButtonRef.current.innerHTML = '';
      idApi.renderButton(googleButtonRef.current, {
        type: 'standard',
        theme: 'filled_black',
        size: 'large',
        shape: 'pill',
        text: 'continue_with',
        width: 320,
      });
      setGoogleReady(true);
    };

    if (googleIdApi()) {
      render();
    } else {
      const existing = document.querySelector<HTMLScriptElement>(
        'script[src="https://accounts.google.com/gsi/client"]',
      );
      const script = existing ?? document.createElement('script');
      script.src = 'https://accounts.google.com/gsi/client';
      script.async = true;
      script.defer = true;
      script.onload = render;
      script.onerror = () => {
        if (!cancelled) {
          setError('Could not load the Google sign-in script. Check your connection and reload the page.');
        }
      };
      if (!existing) document.head.appendChild(script);
    }
    return () => {
      cancelled = true;
    };
  }, [mode]);

  /* ----- submit handlers ----- */

  async function submitSignIn(e: React.FormEvent) {
    e.preventDefault();
    setBusy(true);
    setError(null);
    setSuccess(null);
    try {
      const result = await api.login(email.trim(), password);
      onSignedIn(result.user, result.token);
    } catch (err) {
      setError(serverError(err, 'Invalid email or password. Use the demo credentials below.'));
    } finally {
      setBusy(false);
    }
  }

  async function submitSignUp(e: React.FormEvent) {
    e.preventDefault();
    const cleanHandle = handle.trim().replace(/^@/, '');
    const errors: Record<string, string> = {};
    if (!name.trim()) errors.name = 'Enter your name.';
    if (!HANDLE_RE.test(cleanHandle)) {
      errors.handle = 'Username must be 3-15 characters: letters, numbers or underscores.';
    }
    if (!EMAIL_RE.test(signupEmail.trim())) errors.signupEmail = 'Enter a valid email address.';
    if (signupPassword.length < 6) errors.signupPassword = 'Password must be at least 6 characters.';
    if (signupConfirmPassword !== signupPassword) errors.signupConfirmPassword = 'Passwords do not match.';
    setFieldErrors(errors);
    if (Object.keys(errors).length > 0) return;

    setBusy(true);
    setError(null);
    try {
      const result = await api.register(name.trim(), cleanHandle, signupEmail.trim(), signupPassword);
      setSignupPassword('');
      setSignupConfirmPassword('');
      onSignedIn(result.user, result.token);
    } catch (err) {
      // 409 duplicate email/username and 400 validation messages come from the server.
      setError(serverError(err, 'Could not create your account. Please check the details and try again.'));
    } finally {
      setBusy(false);
    }
  }

  async function submitForgot(e: React.FormEvent) {
    e.preventDefault();
    if (!EMAIL_RE.test(forgotEmail.trim())) {
      setFieldErrors({ forgotEmail: 'Enter a valid email address.' });
      return;
    }
    setFieldErrors({});
    setBusy(true);
    setError(null);
    setSuccess(null);
    try {
      const result = await api.forgotPassword(forgotEmail.trim());
      setSuccess(result.message ?? 'If an account exists for that email, a password reset link has been sent.');
    } catch (err) {
      setError(serverError(err, 'Could not send the reset email. Please try again.'));
    } finally {
      setBusy(false);
    }
  }

  async function submitReset(e: React.FormEvent) {
    e.preventDefault();
    if (!resetParams) return;
    const errors: Record<string, string> = {};
    if (newPassword.length < 6) errors.newPassword = 'Password must be at least 6 characters.';
    if (confirmPassword !== newPassword) errors.confirmPassword = 'Passwords do not match.';
    setFieldErrors(errors);
    if (Object.keys(errors).length > 0) return;

    setBusy(true);
    setError(null);
    try {
      const result = await api.resetPassword(resetParams.email, resetParams.token, newPassword);
      setNewPassword('');
      setConfirmPassword('');
      // Drop the reset token from the URL so it is not left in the address bar/history.
      window.history.replaceState(null, '', window.location.pathname);
      setEmail(resetParams.email);
      setPassword('');
      setMode('signin');
      setSuccess(result.message ?? 'Your password has been reset. Sign in with your new password.');
    } catch (err) {
      setError(serverError(err, 'This reset link is invalid or has expired. Request a new one.'));
    } finally {
      setBusy(false);
    }
  }

  const clearFieldError = (field: string) =>
    setFieldErrors((prev) => (prev[field] ? { ...prev, [field]: '' } : prev));

  const headings: Record<Mode, string> = {
    signin: 'Sign in to Chirp',
    signup: 'Create your account',
    forgot: 'Reset your password',
    reset: 'Choose a new password',
  };

  return (
    <div className="login-page">
      <div className="login-brand">
        <BirdMark size={72} />
        <h1>Chirp</h1>
        <p>Happening now, in miniature.</p>
      </div>
      <div className="login-card">
        <h2>{headings[mode]}</h2>
        {mode === 'signin' && (
          <p className="muted">
            Chirp is a social app built for learning and portfolio purposes.
            The demo account below is prefilled - just press Sign in.
          </p>
        )}
        {error && (
          <div className="error-banner" role="alert"><span>{error}</span></div>
        )}
        {success && (
          <div className="success-banner" role="status"><span>{success}</span></div>
        )}

        {mode === 'signin' && (
          <>
            <form onSubmit={(e) => void submitSignIn(e)}>
              <label>
                Email
                <input
                  type="email" value={email} required autoComplete="email"
                  onChange={(e) => setEmail(e.target.value)}
                />
              </label>
              <label>
                Password
                <input
                  type="password" value={password} required autoComplete="current-password"
                  onChange={(e) => setPassword(e.target.value)}
                />
              </label>
              <button className="btn-primary btn-login" disabled={busy}>
                {busy ? 'Signing in...' : 'Sign in'}
              </button>
              <button type="button" className="link-btn" onClick={() => switchMode('forgot')}>
                Forgot password?
              </button>
            </form>
            <p className="muted login-demo">
              Demo credentials: <code>demo@chirp.io</code> / <code>demo1234</code>
            </p>

            <div className="divider"><span>or</span></div>

            <div className="google-area">
              {GOOGLE_CLIENT_ID ? (
                <>
                  <div ref={googleButtonRef} className="google-button" />
                  {!googleReady && <p className="muted">Loading Google sign-in...</p>}
                  {googleBusy && <p className="muted">Signing you in with Google...</p>}
                </>
              ) : (
                <p className="muted google-setup-note">
                  Google login needs setup - add VITE_GOOGLE_CLIENT_ID (see README).
                </p>
              )}
            </div>

            <p className="auth-switch">
              Don&apos;t have an account?{' '}
              <button type="button" className="link-btn" onClick={() => switchMode('signup')}>
                Create account
              </button>
            </p>
            <p className="muted login-demo">{WAKE_HINT}</p>
          </>
        )}

        {mode === 'signup' && (
          <>
            <form onSubmit={(e) => void submitSignUp(e)} noValidate>
              <label>
                Name
                <input
                  type="text" value={name} autoComplete="name" placeholder="Your name"
                  onChange={(e) => { setName(e.target.value); clearFieldError('name'); }}
                />
                {fieldErrors.name && <span className="field-error">{fieldErrors.name}</span>}
              </label>
              <label>
                Username
                <span className="input-wrap">
                  <span className="input-prefix">@</span>
                  <input
                    type="text" value={handle} autoComplete="username" placeholder="username"
                    onChange={(e) => { setHandle(e.target.value); clearFieldError('handle'); }}
                  />
                </span>
                {fieldErrors.handle && <span className="field-error">{fieldErrors.handle}</span>}
              </label>
              <label>
                Email
                <input
                  type="email" value={signupEmail} autoComplete="email" placeholder="you@example.com"
                  onChange={(e) => { setSignupEmail(e.target.value); clearFieldError('signupEmail'); }}
                />
                {fieldErrors.signupEmail && <span className="field-error">{fieldErrors.signupEmail}</span>}
              </label>
              <label>
                Password
                <input
                  type="password" value={signupPassword} autoComplete="new-password"
                  placeholder="At least 6 characters"
                  onChange={(e) => { setSignupPassword(e.target.value); clearFieldError('signupPassword'); }}
                />
                {fieldErrors.signupPassword && <span className="field-error">{fieldErrors.signupPassword}</span>}
              </label>
              <label>
                Confirm password
                <input
                  type="password" value={signupConfirmPassword} autoComplete="new-password"
                  placeholder="Repeat your password"
                  onChange={(e) => { setSignupConfirmPassword(e.target.value); clearFieldError('signupConfirmPassword'); }}
                />
                {fieldErrors.signupConfirmPassword && <span className="field-error">{fieldErrors.signupConfirmPassword}</span>}
              </label>
              <button className="btn-primary btn-login" disabled={busy}>
                {busy ? 'Creating account...' : 'Create account'}
              </button>
            </form>
            <p className="muted login-demo">A welcome email will be sent to your email ID.</p>
            <p className="auth-switch">
              Already have an account?{' '}
              <button type="button" className="link-btn" onClick={() => switchMode('signin')}>
                Sign in
              </button>
            </p>
          </>
        )}

        {mode === 'forgot' && (
          <>
            <p className="muted">
              Enter the email you signed up with and we will send you a link to reset your password.
            </p>
            <form onSubmit={(e) => void submitForgot(e)} noValidate>
              <label>
                Email
                <input
                  type="email" value={forgotEmail} autoComplete="email" placeholder="you@example.com"
                  onChange={(e) => { setForgotEmail(e.target.value); clearFieldError('forgotEmail'); }}
                />
                {fieldErrors.forgotEmail && <span className="field-error">{fieldErrors.forgotEmail}</span>}
              </label>
              <button className="btn-primary btn-login" disabled={busy}>
                {busy ? 'Sending...' : 'Send reset link'}
              </button>
            </form>
            <p className="auth-switch">
              Remembered it?{' '}
              <button type="button" className="link-btn" onClick={() => switchMode('signin')}>
                Back to sign in
              </button>
            </p>
          </>
        )}

        {mode === 'reset' && resetParams && (
          <>
            <p className="muted">Resetting the password for {resetParams.email}.</p>
            <form onSubmit={(e) => void submitReset(e)} noValidate>
              <label>
                New password
                <input
                  type="password" value={newPassword} autoComplete="new-password"
                  placeholder="At least 6 characters"
                  onChange={(e) => { setNewPassword(e.target.value); clearFieldError('newPassword'); }}
                />
                {fieldErrors.newPassword && <span className="field-error">{fieldErrors.newPassword}</span>}
              </label>
              <label>
                Confirm new password
                <input
                  type="password" value={confirmPassword} autoComplete="new-password"
                  placeholder="Repeat the new password"
                  onChange={(e) => { setConfirmPassword(e.target.value); clearFieldError('confirmPassword'); }}
                />
                {fieldErrors.confirmPassword && <span className="field-error">{fieldErrors.confirmPassword}</span>}
              </label>
              <button className="btn-primary btn-login" disabled={busy}>
                {busy ? 'Resetting...' : 'Reset password'}
              </button>
            </form>
            <p className="auth-switch">
              <button type="button" className="link-btn" onClick={() => switchMode('signin')}>
                Back to sign in
              </button>
            </p>
          </>
        )}
      </div>
    </div>
  );
}
