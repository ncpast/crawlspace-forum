export function pluralize(count: number, singular: string, plural: string): string {
    if (count !== 1) {
        return count + " " + plural;
    } else {
        return count + " " + singular;
    }
}

const relNow = new Intl.RelativeTimeFormat("en", {style: "short", numeric: "auto"}, );
const units = [["day", 60000*60*24], ["hour", 60000*60], ["minute", 60000]] as const

export function relTime(bumpedAt?: string, now: number = Date.now()): string {
    if (bumpedAt == null) {
        return "—"
    }
    const time = Date.parse(bumpedAt)
    if (Number.isNaN(time)) {
        return "—"
    }
    let delta = time - now
    if (delta > 0){
        delta = 0
    }
    for (const [unit, ms] of units) {
        if (Math.abs(delta) >= ms) {
            let t = Math.trunc(delta/ms)
            return relNow.format(t, unit)
        }
    }
    return relNow.format(Math.trunc(delta/1000), "second")
}