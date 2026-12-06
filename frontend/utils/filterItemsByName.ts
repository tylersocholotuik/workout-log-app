interface FilterItemsByNameParams<T> {
    items: T[];
    filterValue: string;
    // Extracts the display name from an item. Lets callers reuse this filter
    // for any shape (Exercise.name, ExerciseSettings.exerciseName, etc.)
    // without a shared field name or a growing union type.
    getName: (item: T) => string;
}

// Returns items whose name contains every word in filterValue, regardless of
// order, e.g. filterValue "inc bench" matches "Bench Press (Incline)".
export const filterItemsByName = <T>({
    items,
    filterValue,
    getName,
}: FilterItemsByNameParams<T>): T[] => {
    const splitString = (value: string) =>
        value.split(" ").filter((part) => part.trim() !== "");

    const filterValueParts = splitString(filterValue);

    if (filterValueParts.length === 0) {
        return items;
    }

    return items.filter((item) => {
        const nameParts = splitString(getName(item));

        return filterValueParts.every((filterPart) =>
            nameParts.some((namePart) =>
                namePart.toLowerCase().includes(filterPart.toLowerCase())
            )
        );
    });
};
