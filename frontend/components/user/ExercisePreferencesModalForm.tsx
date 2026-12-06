import {Key, useMemo, useState} from "react";
import {
    Modal,
    ModalContent,
    ModalHeader,
    ModalBody,
    ModalFooter,
    Button,
    Form,
    Autocomplete,
    AutocompleteItem,
    RadioGroup,
    Radio,
    Spinner,
    Alert,
} from "@heroui/react";
import {useExercises} from "@/hooks/useExercises";
import {useSettings} from "@/components/user/SettingsProvider";
import {filterItemsByName} from "@/utils/filterItemsByName";
import {DistanceUnit, EffortRatingType, Exercise, ExerciseSettings, WeightUnit} from "@/types";
import {DISTANCE_UNIT_LABELS} from "@/lib/constants/labels";

interface ExercisePreferencesModalFormProps {
    isOpen: boolean;
    onOpenChange: () => void;
    existingSettings?: ExerciseSettings;
}

export default function ExercisePreferencesModalForm({isOpen, onOpenChange, existingSettings}: ExercisePreferencesModalFormProps) {
    const {exercises, isLoadingExercises} = useExercises();
    const {
        saveExerciseSettings, 
        isSaveExerciseSettingsPending, 
        settings, 
        isLoading: isSettingsLoading,
        allExerciseSettings,
        isExerciseSettingsLoading
    } = useSettings();
    
    const [formData, setFormData] = useState({
       exerciseId: existingSettings?.exerciseId ?? 0,
       weightUnit: existingSettings?.weightUnit ?? null,
       distanceUnit: existingSettings?.distanceUnit ?? null,
       effortType: existingSettings?.effortType ?? null,
       showOneRepMax: existingSettings?.showOneRepMax ?? null,
    });
    const [filterValue, setFilterValue] = useState(existingSettings?.exerciseName ?? "");
    
    const filteredExercises = useMemo(
        () => filterItemsByName({
            items: exercises,
            filterValue,
            getName: (exercise: Exercise) => exercise.name,
        }),
        [exercises, filterValue]
    );
    
    const selectedExerciseType = useMemo(
        () => {
            return existingSettings 
                ? existingSettings.exerciseType 
                : exercises.find((exercise: Exercise) => 
                    exercise.id === formData.exerciseId)?.exerciseType ?? null;
        },
        [formData.exerciseId, exercises, existingSettings]
    );
    
    const isDirty = useMemo(
        () => {
            if (!existingSettings) {
                return formData.weightUnit !== null
                    || formData.distanceUnit !== null
                    || formData.effortType !== null
                    || formData.showOneRepMax !== null;
            } else{
                return formData.exerciseId !== existingSettings.exerciseId
                    || formData.weightUnit !== existingSettings.weightUnit
                    || formData.distanceUnit !== existingSettings.distanceUnit
                    || formData.effortType !== existingSettings.effortType
                    || formData.showOneRepMax !== existingSettings.showOneRepMax;
            }
        },
        [formData, existingSettings]
    );
    
    // Check if all settings match the defaults for the selected exercise type
    // This is used to disable the save button when all settings are default (add mode only)
    const isAllDefault = useMemo(
        () => {
            // In edit mode, allow the save button to be enabled if all settings match defaults
            // This allows the user to delete their settings by setting all values to default
            if (existingSettings) return false
            
            switch (selectedExerciseType) {
                case "reps":
                    return (formData.weightUnit === null || formData.weightUnit === settings?.weightUnit)
                        && (formData.effortType === null || formData.effortType === settings?.effortType)
                        && (formData.showOneRepMax === null || formData.showOneRepMax === settings?.showOneRepMax);
                case "distance":
                    return (formData.weightUnit === null || formData.weightUnit === settings?.weightUnit)
                        && (formData.distanceUnit === null || formData.distanceUnit === settings?.distanceUnit);
                case "time":
                    return formData.weightUnit === null || formData.weightUnit === settings?.weightUnit;
                case "cardio":
                    return formData.distanceUnit === null || formData.distanceUnit === settings?.distanceUnit;
                default:
                    return true;
            }
        },
        [formData, settings, selectedExerciseType, existingSettings]
    );
    
    const onSelectionChange = (key: Key | null) => {
        const id = key !== null ? Number(key) : 0;
        setFormData((prev) => ({ ...prev, exerciseId: id }));
        setFilterValue(exercises.find((exercise: Exercise) => exercise.id === id)?.name ?? "");
    }
    
    type RadioValue = WeightUnit | DistanceUnit | EffortRatingType | null;
    
    const onRadioValueChange = (field: keyof typeof formData, newValue: string) => {
        setFormData((prev) => ({
            ...prev,
            [field]: newValue === "default" ? null : newValue as RadioValue,
        }));
    }
    
    const onShowOneRepMaxChange = (newValue: string) => {
        setFormData((prev) => ({
            ...prev,
            showOneRepMax: newValue === "default" ? null : newValue === "true",
        }));
    }
    
    const renderWeightUnitRadioGroup = () => {
        return (
            <RadioGroup
                size="sm"
                className="w-full"
                label="Weight Unit"
                id="weight-unit"
                name="weight-unit"
                orientation="horizontal"
                value={formData.weightUnit ?? "default"}
                onValueChange={(newValue) => onRadioValueChange("weightUnit", newValue)}
            >
                <Radio value="lbs">lbs {settings?.weightUnit === "lbs" ? "(Default)" : ""}</Radio>
                <Radio value="kg">kg {settings?.weightUnit === "kg" ? "(Default)" : ""}</Radio>
                <Radio value="default">Default</Radio>
            </RadioGroup>
        )    
    };
    
    const renderDistanceUnitRadioGroup = () => {
        return (
            <RadioGroup
                size="sm"
                className="w-full"
                label="Distance Unit"
                id="distance-unit"
                name="distance-unit"
                orientation="horizontal"
                value={formData.distanceUnit ?? "default"}
                onValueChange={(newValue) => onRadioValueChange("distanceUnit", newValue)}
            >
                {Object.entries(DISTANCE_UNIT_LABELS).map(([key, label]) => (
                    <Radio key={key} value={key}>
                        {label} {settings?.distanceUnit === key ? "(Default)" : ""}
                    </Radio>
                ))}
                <Radio value="default">Default</Radio>
            </RadioGroup>
        )
    };
    
    const renderEffortTypeRadioGroup = () => {
        return (
            <RadioGroup
                size="sm"
                className="w-full"
                label="Effort Rating Type"
                id="effort-type"
                name="effort-type"
                orientation="vertical"
                value={formData.effortType ?? "default"}
                onValueChange={(newValue) => onRadioValueChange("effortType", newValue)}
            >
                <Radio
                    value="rpe"
                    description="Rate of Perceived Exertion"
                >
                    RPE {settings?.effortType === "rpe" ? "(Default)" : ""}
                </Radio>
                <Radio
                    value="rir"
                    description="Reps In Reserve"
                >
                    RIR {settings?.effortType === "rir" ? "(Default)" : ""}
                </Radio>
                <Radio value="default">Default</Radio>
            </RadioGroup>
        )
    };
    
    const renderShowOneRepMaxRadioGroup = () => {
        return (
            <RadioGroup
                size="sm"
                className="w-full"
                label="Show e1RM"
                id="show-e1rm"
                name="show-e1rm"
                orientation="horizontal"
                value={formData.showOneRepMax === null ? "default" : formData.showOneRepMax ? "true" : "false"}
                onValueChange={onShowOneRepMaxChange}
            >
                <Radio value="true">Yes {settings?.showOneRepMax === true ? "(Default)" : ""}</Radio>
                <Radio value="false">No {settings?.showOneRepMax === false ? "(Default)" : ""}</Radio>
                <Radio value="default">Default</Radio>
            </RadioGroup>
        )
    };
    
    const renderRadioGroups = () => {
        if (!selectedExerciseType) return null;
        
        switch (selectedExerciseType) {
            case "reps":
                return (
                    <>
                        {renderWeightUnitRadioGroup()}
                        {renderEffortTypeRadioGroup()}
                        {renderShowOneRepMaxRadioGroup()}
                    </>
                )
            case "distance":
                return (
                    <>
                        {renderWeightUnitRadioGroup()}
                        {renderDistanceUnitRadioGroup()}
                    </>
                )
            case "time":
                return (
                    renderWeightUnitRadioGroup()
                )
            case "cardio":
                return (
                    renderDistanceUnitRadioGroup()
                )
        }
    };
    
    const handleSubmit = (e: React.FormEvent<HTMLFormElement>) => {
        e.preventDefault();
        saveExerciseSettings(formData.exerciseId, {
            weightUnit: formData.weightUnit,
            distanceUnit: formData.distanceUnit,
            effortType: formData.effortType,
            showOneRepMax: formData.showOneRepMax,
        });
        handleOpenChange(false);
    };
    
    const clearState = () => {
        setFormData({
            exerciseId: 0,
            weightUnit: null,
            distanceUnit: null,
            effortType: null,
            showOneRepMax: null,
        });
        setFilterValue("");
    };

    const handleOpenChange = (open: boolean) => {
        if (!open) {
            clearState();
        }
        onOpenChange();
    }
    
    const handleCancel = () => {
        clearState();
        onOpenChange();
    };
    
    return (
        <Modal isOpen={isOpen} placement="top-center" onOpenChange={handleOpenChange}>
            <ModalContent>
                {(onClose) => (
                    <>
                        <ModalHeader>
                            <h2 className="text-lg">
                                {existingSettings ? "Edit" : "Add"} Exercise Preference
                            </h2>
                        </ModalHeader>
                        <ModalBody>
                            <Form
                                id="exercise-preferences-form"
                                validationBehavior="native"
                                onSubmit={handleSubmit}
                            >
                                <div className="flex w-full flex-col gap-4">
                                    <Autocomplete
                                        fullWidth
                                        isRequired
                                        isLoading={isLoadingExercises || isExerciseSettingsLoading}
                                        isDisabled={existingSettings !== undefined}
                                        // Disable exercises that already have settings
                                        disabledKeys={allExerciseSettings.map((s: ExerciseSettings) => String(s.exerciseId))}
                                        items={filteredExercises}
                                        id="exercise"
                                        label="Exercise"
                                        placeholder="Search exercises..."
                                        selectedKey={formData.exerciseId ? String(formData.exerciseId) : null}
                                        inputValue={filterValue}
                                        onInputChange={setFilterValue}
                                        onSelectionChange={onSelectionChange}
                                    >
                                        {(item: Exercise) => <AutocompleteItem key={item.id}>{item.name}</AutocompleteItem>}
                                    </Autocomplete>
                                    {isSettingsLoading ? <Spinner /> : renderRadioGroups()}
                                </div>
                            </Form>
                            <Alert
                                className="mt-4"    
                                color="warning"
                                variant="flat"
                                title={`
                                    Exercises preferences cannot be saved if all settings are set to their default values.
                                    If an existing exercise preference is edited back to its default values, it will be deleted.
                                `}
                            />
                        </ModalBody>
                        <ModalFooter>
                            <Button 
                                color="default"
                                variant="flat"
                                size="sm"
                                onPress={handleCancel}
                            >
                                Cancel
                            </Button>
                            <Button 
                                color="primary"
                                size="sm"
                                type="submit"
                                form="exercise-preferences-form"
                                isLoading={isSaveExerciseSettingsPending}
                                isDisabled={isSaveExerciseSettingsPending 
                                    || !isDirty 
                                    || formData.exerciseId === 0 
                                    || isAllDefault
                                }
                            >
                                Save
                            </Button>
                        </ModalFooter>
                    </>
                )}
            </ModalContent>
        </Modal>
    );
};