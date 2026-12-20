import { useState, type SubmitEvent } from "react";
import { login } from "../lib/auth";
import { LIMITS } from "../lib/limits";
import { validateLogin } from "../lib/validate";
import PasswordField from "./PasswordField";

export default function LoginForm() {
    const [username, setUsername] = useState("");
    const [password, setPassword] = useState("");
    const [error, setError] = useState<string | null>(null);
    const [submitting, setSubmitting] = useState(false);

    async function handleSubmit(e: SubmitEvent<HTMLFormElement>) {
        e.preventDefault();
        setError(null);

        const u = username.trim();
        const problem = validateLogin(u, password);
        if (problem) {
            setError(problem);
            return;
        }

        setSubmitting(true);
        const res = await login(u, password);

        if (!res.ok) {
            setError(res.error);
            setSubmitting(false);
            return;
        }

        // full load so the sidebar account tab mounts again and fetches the new session
        window.location.assign("/");
    }

    return (
        <form className="post-form" onSubmit={handleSubmit}>
            <h3>Log in</h3>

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
                autoComplete="current-password"
                maxLength={LIMITS.passwordMax}
            />

            {error && <p className="form-error">{error}</p>}

            <button type="submit" disabled={submitting}>
                {submitting ? "Logging in..." : "Log in"}
            </button>
        </form>
    );
}