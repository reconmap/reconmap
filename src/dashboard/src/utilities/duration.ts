/** How long something took, or has been going on for if it has not ended, e.g. "1m 5s". */
export const formatDuration = (start?: string, end?: string): string | null => {
    if (!start) return null;
    const ms = (end ? Date.parse(end) : Date.now()) - Date.parse(start);
    if (!Number.isFinite(ms) || ms < 0) return null;
    const seconds = Math.round(ms / 1000);
    if (seconds < 60) return `${seconds}s`;
    const minutes = Math.floor(seconds / 60);
    if (minutes < 60) return `${minutes}m ${seconds % 60}s`;
    return `${Math.floor(minutes / 60)}h ${minutes % 60}m`;
};
