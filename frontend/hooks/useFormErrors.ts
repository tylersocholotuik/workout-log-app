import { useState } from "react";

export function useFormErrors<T extends Record<string, string>>(initial: T) {
    const [errors, setErrors] = useState<T>(initial);

    const clearFieldError = (field: keyof T) =>
        setErrors((prev) => ({ ...prev, [field]: "" }));

    const clearErrors = () => setErrors(initial);

    return { errors, setErrors, clearFieldError, clearErrors };
}