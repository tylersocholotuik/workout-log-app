import { useState, useEffect } from "react";

import { useRouter } from "next/router";

import {
  Card,
  CardHeader,
  CardBody,
  Tabs,
  Tab,
} from "@heroui/react";

import Head from "next/head";

import { useAuth } from "@/components/auth/AuthProvider";

import LoginForm from "@/components/auth/LoginForm";
import SignupForm from "@/components/auth/SignupForm";

export default function Login() {
  const [selected, setSelected] = useState<number | string>("login");

  const { user, isSignedIn, refreshUser } = useAuth();

  const router = useRouter();
  
  const DEFAULT_PAGE = "/workout/new-workout";

  useEffect(() => {
    if (isSignedIn()) {
      // redirect to home page after sign in
      void router.push(DEFAULT_PAGE);
    }
  }, [user, isSignedIn, router]);

  return (
    <>
      <Head>
        <title>Login</title>
      </Head>
      <div className="container mx-auto px-2 md:px-4 py-6">
        <Card className="max-w-full w-[340px] sm:w-[500px] mx-auto">
          <CardHeader className="justify-center">
            <h2 className="text-lg">Login / Sign up</h2>
          </CardHeader>
          <CardBody className="overflow-hidden">
            <Tabs
              fullWidth
              aria-label="Login or Signup Tabs"
              color="primary"
              selectedKey={selected}
              onSelectionChange={setSelected}
            >
              <Tab key="login" title="Login">
                <LoginForm onSwitchToSignup={() => setSelected("signup")} />
              </Tab>
              <Tab key="signup" title="Sign up">
                <SignupForm onSwitchToLogin={() => setSelected("login")} />
              </Tab>
            </Tabs>
          </CardBody>
        </Card>
      </div>
    </>
  );
}
