import { LIMITS } from "./limits";

export function validatePost(title: string, content: string, author: string, deletePassword: string): string | null {
    if (!title) return "Title is required.";
    if (title.length > LIMITS.title) return `Title must be at most ${LIMITS.title} characters.`;
    if (!content) return "Content is required.";
    if (content.length > LIMITS.content) return `Content must be at most ${LIMITS.content} characters.`;
    if (author.length > LIMITS.author) return `Name must be at most ${LIMITS.author} characters.`;
    if (deletePassword === "") return `Delete password cannot be empty.`;
    if (deletePassword.length > LIMITS.deletePasswordMax) return `Delete password must be at most ${LIMITS.deletePasswordMax} characters.`;
    return null;
}

export function validateReply(content: string, author: string, deletePassword: string): string | null {
    if (!content) return "Content is required.";
    if (content.length > LIMITS.content) return `Content must be at most ${LIMITS.content} characters.`;
    if (author.length > LIMITS.author) return `Name must be at most ${LIMITS.author} characters.`;
    if (deletePassword === "") return `Delete password cannot be empty.`;
    if (deletePassword.length > LIMITS.deletePasswordMax) return `Delete password must be at most ${LIMITS.deletePasswordMax} characters.`;
    return null;
}

export function validateSignup(username: string, password: string): string | null {
    if (!username) return "Username is required.";
    if (!/^[a-zA-Z0-9_]{3,30}$/.test(username)) return "Username must be 3-30 characters and contain only letters, digits or underscores.";
    if (password.length < LIMITS.passwordMin) return `Password must be at least ${LIMITS.passwordMin} characters.`;
    if (password.length > LIMITS.passwordMax) return `I respect your security concerns, but let's be sane. Max ${LIMITS.passwordMax} characters.`;
    return null;
}

export function validateRecover(username: string, recoveryCode: string, password: string): string | null {
    if (!username || !recoveryCode || !password) return "All fields must be filled.";
    if (password.length < LIMITS.passwordMin) return `Password must be at least ${LIMITS.passwordMin} characters.`;
    if (password.length > LIMITS.passwordMax) return `I respect your security concerns, but let's be sane. Max ${LIMITS.passwordMax} characters.`;
    return null;
}

export function validateLogin(username: string, password: string): string | null {
    if (!username || !password) return "All fields must be filled.";
    return null;
}