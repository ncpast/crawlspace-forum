import { useState, type SubmitEvent } from "react";
import { signup } from "../lib/auth";
import { LIMITS } from "../lib/limits";
import { validateSignup } from "../lib/validate";
import PasswordField from "./PasswordField";
import RecoveryCodeNotice from "./RecoveryCodeNotice";

export default function SignupForm() {
    const [username, setUsername] = useState("");
    const [password, setPassword] = useState("");
    const [accepted, setAccepted] = useState(false);
    const [error, setError] = useState<string | null>(null);
    const [submitting, setSubmitting] = useState(false);
    const [recoveryCode, setRecoveryCode] = useState<string | null>(null);

    async function handleSubmit(e: SubmitEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);

        const u = username.trim();
        const problem = validateSignup(u, password);
        if (problem) {
            setError(problem);
            return;
        }
        if (!accepted) {
            setError("You must accept the rules to sign up.");
            return;
        }

        setSubmitting(true);
        const res = await signup(u, password);

        if (!res.ok) {
            setError(res.error);
            setSubmitting(false);
            return;
        }

        setPassword("");
        setRecoveryCode(res.data.recoveryCode);
    }

    if (recoveryCode) {
        return <RecoveryCodeNotice code={recoveryCode} continueHref="/" />;
    }

    return (
        <form className="post-form" onSubmit={handleSubmit}>
            <h3>Create an account</h3>

            <input
                type="text"
                placeholder="Username"
                aria-label="Username"
                value={username}
                maxLength={LIMITS.username}
                autoComplete="username"
                onChange={(e) => setUsername(e.target.value)}
            />

            <PasswordField
                value={password}
                onChange={setPassword}
                autoComplete="new-password"
                maxLength={LIMITS.passwordMax}
            />

            <label className="check">
                <input type="checkbox" checked={accepted} onChange={(e) => setAccepted(e.target.checked)} />
                <span>
                    I accept the{" "}
                    <a href="/rules" target="_blank" rel="noopener">rules</a>
                </span>
            </label>

            {error && <p className="form-error">{error}</p>}

            <button type="submit" disabled={submitting}>
                {submitting ? "Creating..." : "Sign up"}
            </button>
        </form>
    );
}