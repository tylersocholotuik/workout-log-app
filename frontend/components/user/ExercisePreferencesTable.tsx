import {useMemo, useState} from "react";
import {
    Table,
    TableHeader,
    TableColumn,
    TableRow,
    TableCell,
    TableBody,
    Button,
    Dropdown,
    DropdownMenu,
    DropdownItem,
    DropdownTrigger,
    Input,
    useDisclosure,
} from "@heroui/react";
import ExercisePreferencesModalForm from "@/components/user/ExercisePreferencesModalForm";
import ConfirmationModal from "@/components/shared/ConfirmationModal";
import {Icon} from "@iconify/react";
import {DeleteIcon} from "@/icons/DeleteIcon";
import {EditIcon} from "@/icons/EditIcon";
import {userExerciseSettingsByExerciseIdQueryKey, userExerciseSettingsQueryKey, useSettings} from "@/components/user/SettingsProvider";
import {ExerciseSettings} from "@/types";
import {DISTANCE_UNIT_LABELS} from "@/lib/constants/labels";
import {Key} from "react";
import {SearchIcon} from "@/icons/SearchIcon";
import {filterItemsByName} from "@/utils/filterItemsByName";
import {useMutation, useQueryClient} from "@tanstack/react-query";
import {deleteUserExerciseSettings} from "@/lib/api/users";
import {useAuth} from "@/components/auth/AuthProvider";

export default function ExercisePreferencesTable() {
    const {allExerciseSettings, isLoading} = useSettings();
    const [filterValue, setFilterValue] = useState("");
    const [existingSettings, setExistingSettings] = useState<ExerciseSettings | undefined>(undefined);

    const filteredSettings = useMemo(
        () => {
            return filterItemsByName({
                items: allExerciseSettings,
                filterValue,
                getName: (setting: ExerciseSettings) => setting.exerciseName,
            });
        },
        [allExerciseSettings, filterValue]
    );
    
    const columns = [
        { name: "Exercise", key: "exerciseName" },
        { name: "Weight Unit", key: "weightUnit" },
        { name: "Distance Unit", key: "distanceUnit" },
        { name: "Effort Type", key: "effortType" },
        { name: "Show e1RM", key: "showOneRepMax" },
        { name: "Actions", key: "actions" },
    ];
    
    const renderCell = (setting: ExerciseSettings, columnKey: Key) => {
        switch (columnKey) {
            case "exerciseName":
                return setting.exerciseName;
            case "weightUnit":
                return setting.exerciseType === "cardio" 
                    ? "N/A" 
                    : setting.weightUnit ?? "-";
            case "distanceUnit":
                return setting.exerciseType !== "cardio" && setting.exerciseType !== "distance"
                    ? "N/A"
                    : setting.distanceUnit 
                        ? DISTANCE_UNIT_LABELS[setting.distanceUnit] 
                        : "-";
            case "effortType":
                return setting.exerciseType !== "reps" 
                    ? "N/A" 
                    : setting.effortType?.toUpperCase() ?? "-";
            case "showOneRepMax":
                return setting.exerciseType !== "reps" 
                    ? "N/A" 
                    : setting.showOneRepMax 
                        ? "Yes" 
                        : setting.showOneRepMax === false 
                            ? "No" 
                            : "-";
            case "actions":
                return (
                    <>
                        <Dropdown>
                            <DropdownTrigger>
                                <Button
                                    color="default"
                                    size="sm"
                                    variant="light"
                                    isIconOnly
                                    aria-label="Actions"
                                >
                                    <Icon
                                        icon="mdi:dots-vertical"
                                        height="20"
                                        width="20"
                                    />
                                </Button>
                            </DropdownTrigger>
                            <DropdownMenu>
                                <DropdownItem 
                                    key="edit"
                                    startContent={
                                        <EditIcon />
                                    }
                                    onPress={() => editExercisePreference(setting)}
                                >
                                Edit
                            </DropdownItem>
                                <DropdownItem 
                                    key="delete" 
                                    color="danger"
                                    className="text-danger"
                                    startContent={
                                        <DeleteIcon />
                                    }
                                    onPress={() => deleteExercisePreference(setting)}
                                >
                                    Delete
                                </DropdownItem>
                            </DropdownMenu>
                        </Dropdown>
                    </>
                );
            default:
                return "";
        }
    };
    
    const exercisePreferencesModal = useDisclosure();
    
    // Forces ExercisePreferencesModalForm to remount on every open, so its
    // useState initializers re-run against the latest existingSettings.
    const [formKey, setFormKey] = useState(0);
    
    const addNewExercisePreference = () => {
        setExistingSettings(undefined);
        setFormKey((prev) => prev + 1);
        exercisePreferencesModal.onOpenChange();
    };
    
    const editExercisePreference = (setting: ExerciseSettings) => {
        setExistingSettings(setting);
        setFormKey((prev) => prev + 1);
        exercisePreferencesModal.onOpenChange();
    };

    const deleteExercisePreferenceModal = useDisclosure();

    const queryClient = useQueryClient();
    
    const {user} = useAuth();

    const deleteExerciseSettingsMutation = useMutation({
        mutationFn: (exerciseId: number) => deleteUserExerciseSettings(exerciseId),
        onSuccess: (_, exerciseId) => {
            queryClient.setQueryData(
                userExerciseSettingsByExerciseIdQueryKey(user?.id, exerciseId),
                null
            );
            queryClient.setQueryData(
                userExerciseSettingsQueryKey(user?.id),
                (oldSettings: ExerciseSettings[] | undefined) => {
                    if (!oldSettings) return [];
                    return oldSettings.filter((setting) => setting.exerciseId !== exerciseId);
                }
            );
            deleteExercisePreferenceModal.onClose();
        }
    });

    const deleteExercisePreference = (setting: ExerciseSettings) => {
        setExistingSettings(setting);
        deleteExercisePreferenceModal.onOpenChange();
    }
    
    return (
        <>
            <h3 className="text-large mt-4">Exercise Preferences</h3>
            <p className="text-small text-foreground-500 mb-4">
                Override the default preferences for specific exercises
            </p>
            
            <div className="flex justify-between items-end gap-4 mb-4">
                <Input
                    className="w-3/4 lg:w-1/2 mt-4"
                    placeholder="Search exercise preferences..."
                    size="sm"
                    startContent={<SearchIcon/>}
                    value={filterValue}
                    onClear={() => setFilterValue("")}
                    onValueChange={setFilterValue}
                />
                <div className="w-1/4 lg:w-1/2 flex justify-end">
                    <Button
                        color="primary"
                        size="sm"
                        onPress={addNewExercisePreference}
                        endContent={
                            <Icon icon="mdi:plus"
                                  height="20"
                                  width="20"
                            />
                        }
                    >
                        Add New
                    </Button>
                </div>
            </div>
            <Table
                isCompact
            >
                <TableHeader columns={columns} >
                    {(column) => (
                        <TableColumn  key={column.key}> 
                            {column.name}
                        </TableColumn>
                    )}
                </TableHeader>
                <TableBody 
                    emptyContent="No exercise settings found" 
                    isLoading={isLoading} 
                    items={filteredSettings}
                >
                    {(setting) => (
                        <TableRow key={setting.exerciseId}>
                            {(columnKey) => (
                                <TableCell key={columnKey}>
                                    {renderCell(setting, columnKey)}
                                </TableCell>
                            )}
                        </TableRow>
                    )}
                </TableBody>
            </Table>
            
            <ExercisePreferencesModalForm 
                key={formKey}
                isOpen={exercisePreferencesModal.isOpen} 
                onOpenChange={exercisePreferencesModal.onOpenChange}
                existingSettings={existingSettings}
            />
            
            <ConfirmationModal
                isOpen={deleteExercisePreferenceModal.isOpen}
                onOpenChange={deleteExercisePreferenceModal.onOpenChange}
                headerText="Delete Exercise Preference"
                bodyText="Are you sure you want to delete this exercise preference? This action cannot be undone."
                confirmButtonText="Delete"
                confirmButtonColor="danger"
                confirmFunction={() => {
                    if (existingSettings) {
                        deleteExerciseSettingsMutation.mutate(existingSettings.exerciseId);
                    }
                }}
            />
        </>
    )
}