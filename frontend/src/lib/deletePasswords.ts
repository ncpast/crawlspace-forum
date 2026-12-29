function keyFor(id: string | number) {
    return `crawlspace:delete-password:${id}`;
}

export function savePassword(id: string | number, password: string) {
    try {
        localStorage.setItem(keyFor(id), password);
    } catch {}
}

export function getPassword(id: string | number): string | null {
    try {
        return localStorage.getItem(keyFor(id))
    } catch {
        return null;
    }
}

export function removePassword(id: string | number) {
    try {
        localStorage.removeItem(keyFor(id));
    } catch {}
}