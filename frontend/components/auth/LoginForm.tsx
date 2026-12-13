import { useState } from "react";

import { useMutation } from "@tanstack/react-query";

import { login } from "@/lib/api/auth";

import {
    Form,
    Input,
    Button,
    Link,
    addToast,
    useDisclosure,
} from "@heroui/react";

import { useAuth } from "@/components/auth/AuthProvider";

import { useFormErrors } from "@/hooks/useFormErrors";

import {
    runValidators,
    validateEmail,
    validatePassword
} from "@/lib/validation/userValidation";

import ForgotPasswordModal from "@/components/auth/ForgotPasswordModal";

interface LoginFormProps {
    onSwitchToSignup: () => void;
}

export default function LoginForm({ onSwitchToSignup }: LoginFormProps) {
    
    const [formData, setFormData] = useState({
        email: "",
        password: "",
    });
    
    const { errors, setErrors, clearFieldError } = useFormErrors({
        email: "",
        password: "",
    });
    
    const { refreshUser } = useAuth();

    const forgotPasswordModal = useDisclosure();

    const loginMutation = useMutation({
        mutationFn: login,
        onSuccess: (data) => {
            refreshUser(data.user); // Update user state immediately, no extra fetch needed

            addToast({
                description: `Welcome ${data.user.displayName || data.user.firstName}!`,
                color: "success",
            });
        },
        onError: (error) => {
            const errorMessage = error instanceof Error ? error.message : "An unknown error occurred.";
            setErrors({ ...errors, email: errorMessage, password: errorMessage });
        },
    });

    const loginWithPassword = (e: React.FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        
        const validationErrors = runValidators(formData, {
            email: validateEmail,
            password: validatePassword
        });

        setErrors({
            email: validationErrors.email ?? "",
            password: validationErrors.password ?? "",
        });

        if (Object.keys(validationErrors).length > 0) {
            return;
        }

        loginMutation.mutate({ email: formData.email, password: formData.password });
    };
    
    return (
        <>
            <div className="flex flex-col items-center gap-6">
                <h3 className="mt-4">Login with Email & Password</h3>
                <Form
                    id="password-login-form"
                    onSubmit={loginWithPassword}
                    className="w-full"
                    validationBehavior="aria"
                >
                    <div className="flex flex-col gap-4 w-full">
                        <Input
                            isRequired
                            label="Email"
                            placeholder="Enter your email"
                            type="email"
                            variant="bordered"
                            validate={() => errors.email || undefined}
                            name="email"
                            value={formData.email}
                            onValueChange={(value) => setFormData({...formData, email: value})}
                            onChange={() => clearFieldError("email")}
                        />
                        <Input
                            isRequired
                            label="Password"
                            name="password"
                            placeholder="Enter your password"
                            type="password"
                            variant="bordered"
                            validate={() => errors.password || undefined}
                            value={formData.password}
                            onValueChange={(value) => setFormData({...formData, password: value})}
                            onChange={() => clearFieldError("password")}
                        />
                    </div>
                </Form>
                <p className="test-sm">
                    <Link
                        className="hover:cursor-pointer"
                        onPress={forgotPasswordModal.onOpen}
                    >
                        Forgot your password?
                    </Link>
                </p>
                <div className="w-full">
                    <Button
                        fullWidth
                        color="primary"
                        type="submit"
                        form="password-login-form"
                        isLoading={loginMutation.isPending}
                    >
                        Login
                    </Button>
                </div>
                <p className="text-sm">
                    Don&#39;t have an account?&nbsp;
                    <Link
                        className="hover:cursor-pointer"
                        onPress={onSwitchToSignup}
                    >
                        Sign up
                    </Link>
                </p>
            </div>

            <ForgotPasswordModal
                isOpen={forgotPasswordModal.isOpen}
                onOpenChange={forgotPasswordModal.onOpenChange}
            />
        </>
    )
}