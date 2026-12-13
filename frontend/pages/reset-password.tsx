import {useState} from "react";

import { useMutation } from "@tanstack/react-query";

import {
    Button,
    Form,
    Input,
    addToast,
    Card,
    CardHeader,
    CardBody,
    CardFooter,
} from "@heroui/react";

import {resetPassword} from "@/lib/api/auth";

import {
    runValidators,
    validatePassword,
    validatePasswordsMatch
} from "@/lib/validation/userValidation";

import { useFormErrors } from "@/hooks/useFormErrors";

import {useRouter} from "next/router";

import Head from "next/head";

export default function ResetPassword() {
    
    const [formData, setFormData] = useState({
        newPassword: "",
        confirmPassword: ""
    });
    
    const { errors, setErrors, clearFieldError } = useFormErrors({
        newPassword: "",
        confirmPassword: ""
    });

    const router = useRouter();
    
    const resetPasswordMutation = useMutation({
        mutationFn: resetPassword,
        onSuccess: () => {
            addToast({
                title: "Password reset successfully",
                color: "success"
            });

           router.push("/login");
        },
    });

    const onSubmit = (e: React.FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        
        const validationErrors = runValidators(formData, {
            newPassword: validatePassword,
            confirmPassword: () => validatePasswordsMatch(formData.newPassword, formData.confirmPassword)
        });
        
        setErrors({
            newPassword: validationErrors.newPassword ?? "",
            confirmPassword: validationErrors.confirmPassword ?? ""
        });
        
        if (Object.keys(validationErrors).length > 0) return;
        
        if (!router.isReady) {
            return;
        }
        
        if (typeof router.query.token !== "string") {
            addToast({
                title: "Invalid or missing password reset token",
                color: "danger"
            });
            
            return;
        }
        
        resetPasswordMutation.mutate({token: router.query.token as string, newPassword: formData.newPassword});
    };

    const onCancel = async () => {
        await router.push("/login");
    };

    return (
        <>
            <Head>
                <title>Reset Password</title>
            </Head>
            <div className="container mx-auto px-2 md:px-4 py-6">
                <Card className="max-w-full w-[340px] sm:w-[500px] mx-auto">
                    <CardHeader className="justify-center">
                        <h2 className="text-lg">Reset Password</h2>
                    </CardHeader>
                    <CardBody className="overflow-hidden">
                        <div className="flex flex-col items-center gap-6">
                            <Form
                                id="reset-password-form"
                                onSubmit={onSubmit}
                                className="w-full"
                                validationBehavior="aria"
                            >
                                <div className="flex flex-col gap-4 w-full">
                                    <Input
                                        isRequired
                                        label="New Password"
                                        placeholder="Enter your new password"
                                        type="password"
                                        variant="bordered"
                                        validate={() => errors.newPassword || undefined}
                                        name="newPassword"
                                        value={formData.newPassword}
                                        onValueChange={(s) => setFormData((prev) => ({...prev, newPassword: s}))}
                                        onChange={() => {
                                            clearFieldError("newPassword");
                                            clearFieldError("confirmPassword");
                                        }}
                                    />
                                    <Input
                                        isRequired
                                        label="Confirm Password"
                                        name="confirmPassword"
                                        placeholder="Confirm your new password"
                                        type="password"
                                        variant="bordered"
                                        validate={() => errors.confirmPassword || undefined}
                                        value={formData.confirmPassword}
                                        onValueChange={(s) => setFormData((prev) => ({...prev, confirmPassword: s}))}
                                        onChange={() => {
                                            clearFieldError("confirmPassword");
                                            clearFieldError("newPassword");
                                        }}
                                    />
                                </div>
                            </Form>
                            <CardFooter className="justify-end gap-2">
                                <Button
                                    color="default"
                                    variant="flat"
                                    onPress={onCancel}
                                >
                                    Cancel
                                </Button>
                                <Button
                                    color="primary"
                                    variant="solid"
                                    type="submit"
                                    form="reset-password-form"
                                    isLoading={resetPasswordMutation.isPending}
                                >
                                    Reset Password
                                </Button>
                            </CardFooter>
                        </div>
                    </CardBody>
                </Card>
            </div>
        </>
    );
}