import { WeightUnit, DistanceUnit, EffortRatingType, ExerciseType, Theme } from "@/types";

export interface User {
    id: string;
    email: string;
    firstName: string;
    lastName: string;
    displayName: string | null;
    isAdmin: boolean;
}

export interface UserSettings {
    theme: Theme;
    weightUnit: WeightUnit;
    distanceUnit: DistanceUnit;
    effortType: EffortRatingType;
    showOneRepMax: boolean;
}

export interface PatchUser {
    email?: string;
    firstName?: string;
    lastName?: string;
    displayName?: string | null;
}

export interface ExerciseSettings {
    exerciseId: number;
    exerciseName: string;
    exerciseType: ExerciseType;
    weightUnit: WeightUnit | null;
    distanceUnit: DistanceUnit | null;
    effortType: EffortRatingType | null;
    showOneRepMax: boolean | null;
}