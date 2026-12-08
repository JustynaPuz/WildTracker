// <input type="datetime-local"> works in local time, while toISOString() returns UTC
export function toLocalInputValue(value) {
    const date = new Date(value);
    return new Date(date.getTime() - date.getTimezoneOffset() * 60000).toISOString().slice(0, 16);
}
