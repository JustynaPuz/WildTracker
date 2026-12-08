import { useRef } from 'react';
// ignores repeated clicks while the previous request is still running
export function useSubmitOnce() {
    const running = useRef(new Set());
    return async (key, action) => {
        if (running.current.has(key))
            return;
        running.current.add(key);
        try {
            await action();
        }
        finally {
            running.current.delete(key);
        }
    };
}
