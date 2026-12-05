import {useQuery} from "@tanstack/react-query";

import {getExercises} from "@/lib/api/exercises";

// Shared query key so SelectExerciseDrawer, ExercisePreferencesModalForm, etc.
// all read/write the same cached exercise list.
export const exercisesQueryKey = ["exercises"] as const;

export const useExercises = () => {
    const {data: exercises = [], isLoading: isLoadingExercises} = useQuery({
        queryKey: exercisesQueryKey,
        queryFn: getExercises,
    });

    return {exercises, isLoadingExercises};
};
