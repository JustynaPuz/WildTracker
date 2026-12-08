// keeps the short message and adds the reason the API gave (problem details)
export function apiError(error, fallback) {
    const data = error?.response?.data;
    const reasons = data?.errors ? Object.values(data.errors).flat().join(' ') : data?.detail;
    return reasons ? `${fallback} ${reasons}` : fallback;
}
