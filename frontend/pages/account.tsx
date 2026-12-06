import Head from "next/head";

import {
    Tabs,
    Tab
} from "@heroui/react";

import ProfileForm from "@/components/user/ProfileForm";
import PreferencesForm from "@/components/user/PreferencesForm";
import PasswordChangeForm from "@/components/user/PasswordChangeForm";
import ExercisePreferencesList from "@/components/user/ExercisePreferencesList";

export default function Account() {
    return (
        <>
            <Head>
                <title>My Account</title>
                <meta
                    property="description"
                    content="Manage your account settings, including profile information, preferences, and password."
                />
            </Head>
            <main>
                <div className="container mx-auto px-2 md:px-4 py-6">
                    <h2 className="text-center text-xl mb-4">
                        My Account
                    </h2>
                    <Tabs
                        className="w-full flex justify-center"
                        variant="underlined"
                        color="primary"
                    >
                        <Tab title="Profile">
                            <ProfileForm />
                        </Tab>
                        <Tab title="Preferences">
                            <PreferencesForm />
                        </Tab>
                        {/*
                            aria-label intentionally differs from the visible
                            title: Playwright's `getByRole('tab', { name:
                            'Preferences' })` substring-matches accessible
                            names, so leaving "Preferences" in this tab's
                            accessible name causes it to match alongside the
                            account Preferences tab (strict-mode violation).
                            This keeps the visible "Exercise Preferences"
                            label while giving the tab an unambiguous
                            accessible name.
                        */}
                        <Tab
                            title="Exercise Preferences"
                            aria-label="Exercise Settings"
                        >
                            <ExercisePreferencesList />
                        </Tab>
                        <Tab title="Security">
                            <PasswordChangeForm />
                        </Tab>
                    </Tabs>
                </div>
            </main>
        </>
    )
}