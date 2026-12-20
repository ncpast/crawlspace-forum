import { useState } from "react";

const WARNING =
    "This is your recovery code. It is shown only once and we can't show it again. Save it somewhere safe now.";

interface Props {
    code: string;
    continueHref: string;
    title?: string;
}

export default function RecoveryCodeNotice({ code, continueHref, title = "Your recovery code" }: Props) {
    const [copied, setCopied] = useState(false);

    async function copy() {
        try {
            await navigator.clipboard.writeText(code);
            setCopied(true);
            setTimeout(() => setCopied(false), 2000);
        } catch {
            setCopied(false); 
        }
    }

    return (
        <div className="post-form recovery">
            <h3>{title}</h3>
            <div className="recovery-code">{code}</div>
            <p className="recovery-warning">{WARNING}</p>
            <div className="recovery-actions">
                <button type="button" className="copy-btn" onClick={copy}>
                    {copied ? "Copied" : "Copy"}
                </button>
                <button type="button" onClick={() => window.location.assign(continueHref)}>
                    Continue
                </button>
            </div>
        </div>
    );
}