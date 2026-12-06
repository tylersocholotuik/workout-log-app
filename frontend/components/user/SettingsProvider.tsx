import {createContext, useContext, useEffect, useCallback, ReactNode} from "react";
import {useQuery, useQueryClient, useMutation} from "@tanstack/react-query";
import {useTheme} from "next-themes";
import {UserSettings, ExerciseSettings, ExerciseType, WeightUnit, DistanceUnit, EffortRatingType} from "@/types";
import {useAuth} from "@/components/auth/AuthProvider";
import {
    getUserSettings,
    getUserExerciseSettings,
    getUserExerciseSettingsByExerciseId,
    upsertUserExerciseSettings,
} from "@/lib/api/users";
import {addToast} from "@heroui/react";

export const userSettingsQueryKey = (userId?: string) => ["userSettings", userId];
export const userExerciseSettingsQueryKey = (userId?: string) => ["userExerciseSettings", userId];
export const userExerciseSettingsByExerciseIdQueryKey = (userId?: string, exerciseId?: number) => ["userExerciseSettings", userId, exerciseId];

export interface ResolvedExerciseDefaults {
    weightUnit: WeightUnit | null,
    distanceUnit: DistanceUnit | null,
    effortType: EffortRatingType,
    showOneRepMax: boolean,
    hasOverride: boolean,
}

interface SettingsContextType {
    settings: UserSettings | null,
    allExerciseSettings: ExerciseSettings[],
    resolveExerciseDefaults: (exerciseId: number, exerciseType: ExerciseType) => Promise<ResolvedExerciseDefaults>,
    saveExerciseSettings: (exerciseId: number, newSettings: Partial<ExerciseSettings>) => void,
    isLoading: boolean,
    isExerciseSettingsLoading: boolean,
    isSaveExerciseSettingsPending: boolean,
}

interface SettingsProviderProps {
    children: ReactNode;
}

export const SettingsContext = createContext<SettingsContextType | undefined>(undefined);

export const useSettings = () => {
    const context = useContext(SettingsContext);
    if (context === undefined) {
        throw new Error("useSettings must be used within a SettingsProvider");
    }
    return context;
};

export default function SettingsProvider({children}: SettingsProviderProps) {

    const {user} = useAuth();
    const {setTheme} = useTheme();
    const queryClient = useQueryClient();

    const queryKey = userSettingsQueryKey(user?.id);

    const {data: settings = null, isLoading} = useQuery({
        queryKey,
        queryFn: getUserSettings,
        enabled: !!user,
    });
    
    const {data: allExerciseSettings = [], isLoading: isExerciseSettingsLoading} = useQuery({
        queryKey: userExerciseSettingsQueryKey(user?.id),
        queryFn: getUserExerciseSettings,
        enabled: !!user,
    });

    const fetchExerciseSettingsById = useCallback(
        async (exerciseId: number): Promise<ExerciseSettings | null> => {
            if (!user) {
                return null;
            }

            return queryClient.query({
                queryKey: userExerciseSettingsByExerciseIdQueryKey(user.id, exerciseId),
                queryFn: () => getUserExerciseSettingsByExerciseId(exerciseId),
                staleTime: "static",
            });
        },
        [queryClient, user]
    );

    // Resolve the effective weight unit, distance unit, effort type, and "show e1RM" setting
    // for an exercise, applying precedence: per-exercise override -> global user settings ->
    // hard default.
    const resolveExerciseDefaults = useCallback(
        async (exerciseId: number, exerciseType: ExerciseType): Promise<ResolvedExerciseDefaults> => {
            const override = await fetchExerciseSettingsById(exerciseId);

            const weightUnit = exerciseType !== "cardio"
                ? override?.weightUnit ?? settings?.weightUnit ?? "lbs"
                : null;

            const distanceUnit = exerciseType === "cardio" || exerciseType === "distance"
                ? override?.distanceUnit ?? settings?.distanceUnit ?? "meters"
                : null;

            const effortType = exerciseType === "reps"
                ? override?.effortType ?? settings?.effortType ?? "rpe"
                : "rpe";

            const showOneRepMax = exerciseType === "reps" 
                ? override?.showOneRepMax ?? settings?.showOneRepMax ?? true
                : false;

            return {weightUnit, distanceUnit, effortType, showOneRepMax, hasOverride: override != null};
        },
        [fetchExerciseSettingsById, settings]
    );
    
    const upsertExerciseSettingsMutation = useMutation({
        mutationFn: (newSettings: { 
            exerciseId: number, 
            settings: Partial<ExerciseSettings> 
        }) => upsertUserExerciseSettings(newSettings.exerciseId, newSettings.settings),
        onSuccess: (newSettings, variables) => {
            if (newSettings === null) {
                // If the settings were deleted (i.e., the user set all settings to their default values),
                // get the exerciseId from the mutation variables since there is no response body to read it from.
                const {exerciseId} = variables;

                queryClient.setQueryData(userExerciseSettingsByExerciseIdQueryKey(user?.id, exerciseId), null);
                queryClient.setQueryData(
                    userExerciseSettingsQueryKey(user?.id),
                    (oldSettings: ExerciseSettings[] | undefined) =>
                        oldSettings?.filter(s => s.exerciseId !== exerciseId));

                addToast({
                    description: "Exercise setting was deleted. All settings for this exercise are now using the user's default settings.",
                    color: "warning"
                })
            } else {
                queryClient.setQueryData(userExerciseSettingsByExerciseIdQueryKey(user?.id, newSettings.exerciseId), newSettings);
                queryClient.setQueryData(
                    userExerciseSettingsQueryKey(user?.id),
                    (oldSettings: ExerciseSettings[] | undefined) => {
                        if (!oldSettings) return [newSettings];
                        if (oldSettings.some(s => s.exerciseId === newSettings.exerciseId)) {
                            return oldSettings.map(s => s.exerciseId === newSettings.exerciseId ? newSettings : s);
                        } else {
                            return [...oldSettings, newSettings].sort((a, b) =>
                                a.exerciseName.localeCompare(b.exerciseName));
                        }
                    });

                addToast({
                    description: "Exercise settings saved!",
                    color: "success"
                })   
            }
        }
    });
    
    const saveExerciseSettings = (exerciseId: number, newSettings: Partial<ExerciseSettings>) => {
            upsertExerciseSettingsMutation.mutate({ exerciseId, settings: newSettings });
    };

    // Update the theme when the user settings load or change
    useEffect(() => {
        if (settings) {
            setTheme(settings.theme);
        }
    }, [settings, setTheme]);

    return (
        <SettingsContext.Provider
            value={{
                settings,
                allExerciseSettings,
                resolveExerciseDefaults,
                isLoading,
                isExerciseSettingsLoading,
                saveExerciseSettings,
                isSaveExerciseSettingsPending: upsertExerciseSettingsMutation.isPending,
            }}
        >
            {children}
        </SettingsContext.Provider>
    )
}