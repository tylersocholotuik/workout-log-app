import { useState } from "react";

import { useMutation } from "@tanstack/react-query";

import { register } from "@/lib/api/auth";

import {
    Form,
    Input,
    Button,
    Link,
    addToast,
} from "@heroui/react";

import { useAuth } from "@/components/auth/AuthProvider";

import { useFormErrors } from "@/hooks/useFormErrors";

import {
    runValidators,
    validateEmail,
    validateFirstName,
    validateLastName,
    validateDisplayName,
    validatePassword,
    validatePasswordsMatch
} from "@/lib/validation/userValidation";

interface SignupFormProps {
    onSwitchToLogin: () => void;
}

export default function SignupForm({ onSwitchToLogin }: SignupFormProps) {
    
    const [formData, setFormData] = useState({
        email: "",
        password: "",
        confirmPassword: "",
        firstName: "",
        lastName: "",
        displayName: ""
    });
    
    const { errors, setErrors, clearFieldError } = useFormErrors({
        email: "",
        password: "",
        confirmPassword: "",
        firstName: "",
        lastName: "",
        displayName: ""
    });
    
    const { refreshUser } = useAuth();
    
    const registerMutation = useMutation({
        mutationFn: register,
        onSuccess: (data) => {
            refreshUser(data.user); // Update user state immediately, no extra fetch needed

            addToast({
                description: `Welcome ${data.user.displayName || data.user.firstName}!`,
                color: "success",
            });
        },
        onError: (error) => {
            const errorMessage = error instanceof Error ? error.message : "An unknown error occurred.";
            
            // Most likely error is that the email is already in use, 
            // so we can just set the email error to the error message
            setErrors({ ...errors, email: errorMessage });
        }
    });

    const registerUser = async (e: React.FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        
        const validationErrors = runValidators(formData, {
            email: validateEmail,
            password: validatePassword,
            confirmPassword: () => validatePasswordsMatch(formData.password, formData.confirmPassword),
            firstName: validateFirstName,
            lastName: validateLastName,
            displayName: validateDisplayName
        });

        setErrors({
            email: validationErrors.email ?? "",
            password: validationErrors.password ?? "",
            confirmPassword: validationErrors.confirmPassword ?? "",
            firstName: validationErrors.firstName ?? "",
            lastName: validationErrors.lastName ?? "",
            displayName: validationErrors.displayName ?? ""
        });
        
        if (Object.keys(validationErrors).length > 0) {
            return;
        }
        
        registerMutation.mutate({
            email: formData.email,
            firstName: formData.firstName,
            lastName: formData.lastName,
            displayName: formData.displayName || undefined,
            password: formData.password,
        });
    };
    
    return (
        <div className="flex flex-col items-center gap-6">
            <h3 className="mt-4">Sign up</h3>
            <Form
                id="signup-form"
                onSubmit={registerUser}
                className="w-full"
                validationBehavior="aria"
            >
                <div className="flex flex-col gap-4 w-full">
                    <Input
                        isRequired
                        label="Email"
                        placeholder="Enter your email"
                        type="email"
                        name="email"
                        variant="bordered"
                        validate={() => errors.email || undefined}
                        value={formData.email}
                        onValueChange={(value) => setFormData({ ...formData, email: value })}
                        onChange={() => clearFieldError("email")}
                    />
                    <Input
                        isRequired
                        label="First Name"
                        name="firstName"
                        placeholder="Enter your first name"
                        type="text"
                        variant="bordered"
                        validate={() => errors.firstName || undefined}
                        value={formData.firstName}
                        onValueChange={(value) => setFormData({ ...formData, firstName: value })}
                        onChange={() => clearFieldError("firstName")}
                    />
                    <Input
                        isRequired
                        label="Last Name"
                        name="lastName"
                        placeholder="Enter your last name"
                        type="text"
                        variant="bordered"
                        validate={() => errors.lastName || undefined}
                        value={formData.lastName}
                        onValueChange={(value) => setFormData({ ...formData, lastName: value })}
                        onChange={() => clearFieldError("lastName")}
                    />
                    <Input
                        label="Display Name (Optional)"
                        name="displayName"
                        placeholder="Enter your display name"
                        description="Maximum 25 characters"
                        maxLength={25}
                        type="text"
                        variant="bordered"
                        validate={() => errors.displayName || undefined}
                        value={formData.displayName}
                        onValueChange={(value) => setFormData({ ...formData, displayName: value })}
                        onChange={() => clearFieldError("displayName")}
                    />
                    <Input
                        isRequired
                        label="Password"
                        name="password"
                        placeholder="Enter your password"
                        description="Minimum 6 characters"
                        type="password"
                        minLength={6}
                        variant="bordered"
                        validate={() => errors.password || undefined}
                        value={formData.password}
                        onValueChange={(value) => setFormData({ ...formData, password: value })}
                        onChange={() => clearFieldError("password")}
                    />
                    <Input
                        isRequired
                        label="Confirm Password"
                        name="confirm_password"
                        placeholder="Enter your password"
                        description="Minimum 6 characters"
                        type="password"
                        minLength={6}
                        variant="bordered"
                        validate={() => errors.confirmPassword || undefined}
                        value={formData.confirmPassword}
                        onValueChange={(value) => setFormData({ ...formData, confirmPassword: value })}
                        onChange={() => clearFieldError("confirmPassword")}
                    />
                </div>
            </Form>
            <div className="w-full mt-4">
                <Button
                    fullWidth
                    color="primary"
                    type="submit"
                    form="signup-form"
                    isLoading={registerMutation.isPending}
                >
                    Sign up
                </Button>
            </div>
            <p className="text-sm">
                Already have an account?&nbsp;
                <Link
                    className="hover:cursor-pointer"
                    onPress={onSwitchToLogin}
                >
                    Login
                </Link>
            </p>
        </div>
    )
}