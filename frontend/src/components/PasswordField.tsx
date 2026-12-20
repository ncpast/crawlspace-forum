import { useState } from "react";

interface Props {
    value: string;
    onChange: (value: string) => void;
    placeholder?: string;
    autoComplete: string;
    maxLength: number;
}

export default function PasswordField({
    value,
    onChange,
    placeholder = "Password",
    autoComplete,
    maxLength,
}: Props) {
    const [shown, setShown] = useState(false);

    return (
        <div className="pw-wrap">
            <input
                type={shown ? "text" : "password"}
                placeholder={placeholder}
                aria-label={placeholder}
                value={value}
                maxLength={maxLength}
                autoComplete={autoComplete}
                onChange={(e) => onChange(e.target.value)}
            />
            <button type="button" className="pw-toggle" onClick={() => setShown((s) => !s)}>
                {shown ? "hide" : "show"}
            </button>
        </div>
    );
}