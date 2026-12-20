import { useEffect, useRef, useState } from "react";
import { getMe, logout } from "../lib/auth";
import type { User } from "../lib/types";

export default function AccountTab() {
    // undefined = loading (or failed, e.g. 429): render nothing
    const [user, setUser] = useState<User | null | undefined>(undefined);
    const [open, setOpen] = useState(false);
    const ref = useRef<HTMLDivElement>(null);

    useEffect(() => {
        let alive = true;
        getMe()
            .then((u) => alive && setUser(u))
            .catch((err) => console.error("getMe failed:", err));
        return () => {
            alive = false;
        };
    }, []);

    useEffect(() => {
        if (!open) return;
        const onDown = (e: MouseEvent) => {
            if (!ref.current?.contains(e.target as Node)) setOpen(false);
        };
        const onKey = (e: KeyboardEvent) => {
            if (e.key === "Escape") setOpen(false);
        };
        document.addEventListener("mousedown", onDown);
        document.addEventListener("keydown", onKey);
        return () => {
            document.removeEventListener("mousedown", onDown);
            document.removeEventListener("keydown", onKey);
        };
    }, [open]);

    async function handleLogout() {
        const res = await logout();
        if (!res.ok) {
            alert(res.error);
            return;
        }
        window.location.reload();
    }

    if (user === undefined) return null;

    if (user === null) {
        return (
            <div className="login-box">
                <p>Log in to post under your name.</p>
                <div className="login-btns">
                    <a className="btn sm" href="/login">Log in</a>
                    <a className="btn ghost sm" href="/signup">Sign up</a>
                </div>
            </div>
        );
    }

    const isStaff = user.role === "Mod" || user.role === "Admin";

    return (
        <div className="account-tab" ref={ref}>
            {open && (
                <div className="account-menu" role="menu">
                    {isStaff && <a href="#" role="menuitem">Mod panel (WIP)</a>}
                    <button type="button" role="menuitem" onClick={handleLogout}>Log out</button>
                </div>
            )}
            <button
                type="button"
                className="account-btn"
                aria-haspopup="menu"
                aria-expanded={open}
                onClick={() => setOpen((o) => !o)}
            >
                <span className="avatar">{user.username.charAt(0).toUpperCase()}</span>
                <span className="who">
                    <span className="name">@{user.username}</span>
                    {isStaff && (
                        <span className="sub">
                            <span className={`badge ${user.role === "Admin" ? "badge-admin" : "badge-mod"}`}>
                                {user.role.toLowerCase()}
                            </span>
                        </span>
                    )}
                </span>
                <span className="chev">⌃</span>
            </button>
        </div>
    );
}