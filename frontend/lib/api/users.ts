import {User, UserSettings, PatchUser, ExerciseSettings} from '@/types';
import {apiRequest, API_URL} from './client';

export const fetchCurrentUser = (): Promise<User | null> =>
    apiRequest(
        `${API_URL}/api/users/me`,
        'Failed to fetch current user',
        { nullStatuses: [401] }
    );

export const getUserSettings = (): Promise<UserSettings> => 
    apiRequest(
        `${API_URL}/api/users/me/settings`,
        'Failed to fetch user settings'
    );

export const getUserExerciseSettings = (): Promise<ExerciseSettings[]> =>
    apiRequest(
        `${API_URL}/api/users/me/settings/exercises`,
        'Failed to fetch user exercise settings'
    );

// Returns null when the user has no override for this exercise yet
export const getUserExerciseSettingsByExerciseId = (exerciseId: number): Promise<ExerciseSettings | null> =>
  apiRequest(
        `${API_URL}/api/users/me/settings/exercises/${exerciseId}`,
        `Failed to fetch user exercise settings for exercise ID ${exerciseId}`
    );

export const updateUserInfo = (userInfo: PatchUser): Promise<User> =>
    apiRequest(
        `${API_URL}/api/users/me`,
        'Failed to update user info',
        {
            method: 'PATCH',
            headers: {
                'Content-Type': 'application/json',
            },
            body: JSON.stringify(userInfo),
        }
    );

export const updateUserSettings = (settings: Partial<UserSettings>): Promise<UserSettings> =>
    apiRequest(
        `${API_URL}/api/users/me/settings`,
        'Failed to update user settings',
        {
            method: 'PATCH',
            headers: {
                'Content-Type': 'application/json',
            },
            body: JSON.stringify(settings),
        }
    );

// Returns null if the override was deleted (i.e., the user set all settings to their default values)
export const upsertUserExerciseSettings = (exerciseId: number, settings: Partial<ExerciseSettings>): Promise<ExerciseSettings | null> =>
    apiRequest(
        `${API_URL}/api/users/me/settings/exercises/${exerciseId}`,
        `Failed to upsert user exercise settings for exercise ID ${exerciseId}`,
        {
            method: 'PUT',
            headers: {
                'Content-Type': 'application/json',
            },
            body: JSON.stringify(settings),
            nullStatuses: [204],
        }
    );

export const deleteUserExerciseSettings = (exerciseId: number): Promise<void> =>
    apiRequest(
        `${API_URL}/api/users/me/settings/exercises/${exerciseId}`,
        `Failed to delete user exercise settings for exercise ID ${exerciseId}`,
        {
            method: 'DELETE',
        }
    );