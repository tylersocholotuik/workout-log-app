import { useState } from "react";

import { useMutation } from "@tanstack/react-query";

import {
    Modal,
    ModalContent,
    ModalHeader,
    ModalBody,
    ModalFooter,
    Button,
    Form,
    Input, 
    addToast,
} from "@heroui/react";

import { sendPasswordResetEmail } from "@/lib/api/auth";

import { 
    runValidators,
    validateEmail
} from "@/lib/validation/userValidation";

import { useFormErrors } from "@/hooks/useFormErrors";

interface ForgotPasswordModalProps {
    isOpen: boolean,
    onOpenChange: () => void
}

export default function ForgotPasswordModal({ isOpen, onOpenChange }: ForgotPasswordModalProps) {
    
    const [formData, setFormData] = useState({ email: "" });
    const { errors, setErrors, clearFieldError, clearErrors } = useFormErrors({ email: "" });

    const sendPasswordResetEmailMutation = useMutation({
        mutationFn: sendPasswordResetEmail,
        onSuccess: () => {
            addToast({
                description: `A password reset link has been sent to ${formData.email}.`,
                color: "success",
            });
            onCancel();
        },
        onError: (error) => {
            setErrors({ email: error instanceof Error ? error.message : "An unknown error occurred" });
        },
    });
    
    const onSubmit = (e: React.FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        
        const validationErrors = runValidators(formData, { email: validateEmail });
        
        setErrors({ email: validationErrors.email ?? "" });
        
        if (Object.keys(validationErrors).length > 0) return;
        
        sendPasswordResetEmailMutation.mutate(formData.email);
    };
    
    const onCancel = () => {
        clearErrors();
        setFormData({ email: "" });
        onOpenChange();
    };

    return (
        <Modal
            isOpen={isOpen}
            onOpenChange={onOpenChange}
            placement="center"
            size="lg"
        >
            <ModalContent>
                {(onClose) => (
                    <>
                        <ModalHeader className="flex flex-col gap-1">
                            <h2 className="text-lg">Forgot Password</h2>
                        </ModalHeader>
                        <ModalBody>
                            <Form
                                id="forgot-password-form"
                                className="w-full"
                                validationBehavior="aria"
                                onSubmit={onSubmit}
                            >
                            <Input
                                label="Email Address"
                                variant="bordered"
                                isRequired
                                maxLength={255}
                                placeholder={"Enter your email address"}
                                errorMessage={errors.email}
                                validate={() => errors.email || undefined}
                                value={formData.email}
                                onValueChange={(value) => setFormData({ email: value })}
                                onChange={() => clearFieldError("email")}
                            />
                            </Form>
                            <p className="text-sm">
                                An email from <span className="font-bold">Workout Log</span> will be sent to your email address with a link to reset your password. Please check your inbox and spam folder for the email.
                            </p>
                        </ModalBody>
                        <ModalFooter>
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
                                form="forgot-password-form"
                                isLoading={sendPasswordResetEmailMutation.isPending}
                            >
                                Send Reset Link
                            </Button>
                        </ModalFooter>
                    </>
                )}
            </ModalContent>
        </Modal>
    );
}
