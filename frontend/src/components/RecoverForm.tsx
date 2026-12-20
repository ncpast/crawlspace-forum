import { useState, type SubmitEvent } from "react";
import { recover } from "../lib/auth";
import { LIMITS } from "../lib/limits";
import { validateRecover } from "../lib/validate";
import PasswordField from "./PasswordField";
import RecoveryCodeNotice from "./RecoveryCodeNotice";

export default function RecoverForm() {
    const [username, setUsername] = useState("");
    const [code, setCode] = useState("");
    const [password, setPassword] = useState("");
    const [error, setError] = useState<string | null>(null);
    const [submitting, setSubmitting] = useState(false);
    const [newCode, setNewCode] = useState<string | null>(null);

    async function handleSubmit(e: SubmitEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);

        const u = username.trim();
        const c = code.trim();
        const problem = validateRecover(u, c, password);
        if (problem) {
            setError(problem);
            return;
        }

        setSubmitting(true);
        const res = await recover(u, c, password);

        if (!res.ok) {
            setError(res.error);
            setSubmitting(false);
            return;
        }

        setPassword("");
        setNewCode(res.data.recoveryCode);
    }

    if (newCode) {
        // recovery logs the user out everywhere, so continue to /login, not /
        return (
            <RecoveryCodeNotice
                code={newCode}
                continueHref="/login"
                title="Password changed. Here is your new recovery code"
            />
        );
    }

    return (
        <form className="post-form" onSubmit={handleSubmit}>
            <h3>Recover your account</h3>

            <input
                type="text"
                placeholder="Username"
                aria-label="Username"
                value={username}
                maxLength={LIMITS.username}
                autoComplete="username"
                onChange={(e) => setUsername(e.target.value)}
            />

            <input
                type="text"
                placeholder="Recovery code"
                aria-label="Recovery code"
                value={code}
                autoComplete="off"
                spellCheck={false}
                onChange={(e) => setCode(e.target.value)}
            />

            <PasswordField
                value={password}
                onChange={setPassword}
                placeholder="New password"
                autoComplete="new-password"
                maxLength={LIMITS.passwordMax}
            />

            {error && <p className="form-error">{error}</p>}

            <button type="submit" disabled={submitting}>
                {submitting ? "Recovering..." : "Set new password"}
            </button>
        </form>
    );
}