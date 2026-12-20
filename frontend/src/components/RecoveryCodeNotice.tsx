import { useState } from "react";

const WARNING =
    "Save this code. It is the only way to reset your password, and we can't show it again.";

const COPY_LABEL = { idle: "Copy", copied: "Copied", failed: "Copy failed" };

interface Props {
    code: string;
    continueHref: string;
    title?: string;
}

export default function RecoveryCodeNotice({ code, continueHref, title = "Your recovery code" }: Props) {
    const [status, setStatus] = useState<"idle" | "copied" | "failed">("idle");

    async function copy() {
        try {
            await navigator.clipboard.writeText(code);
            setStatus("copied");
            setTimeout(() => setStatus("idle"), 2000);
        } catch {
            setStatus("failed");
        }
    }

    return (
        <div className="post-form recovery">
            <h3>{title}</h3>
            <div className="recovery-code">{code}</div>
            <p className="recovery-warning">{WARNING}</p>
            {status === "failed" && (
                <p className="form-error">Couldn't copy automatically. Click the code to select it and copy it yourself.</p>
            )}
            <div className="recovery-actions">
                <button type="button" className="copy-btn" onClick={copy}>
                    {COPY_LABEL[status]}
                </button>
                <button type="button" onClick={() => window.location.assign(continueHref)}>
                    Continue
                </button>
            </div>
        </div>
    );
}