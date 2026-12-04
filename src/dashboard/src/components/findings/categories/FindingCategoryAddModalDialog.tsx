import NativeButton from "components/forms/NativeButton";
import PrimaryButton from "components/ui/buttons/PrimaryButton";
import ModalDialog from "components/ui/ModalDialog";
import { useCreateFindingCategoryMutation } from "api/findings";
import { toast } from "components/ui/toast";
import { useState, type FormEvent } from "react";
import FindingCategoryForm from "./FindingCategoryForm";

const FindingCategoryAddModalDialog = ({ isOpen, onClose, onCancel }: any) => {
    const emptyCategory = { name: "", description: "" };
    const [newCategory, updateNewCategory] = useState(emptyCategory);
    const createCategoryMutation = useCreateFindingCategoryMutation();

    const onCreateCategoryFormSubmit = (event: FormEvent<HTMLFormElement>) => {
        if (!(document.getElementById("finding_category_form") as HTMLFormElement).checkValidity()) {
            return false;
        }

        event.preventDefault();

        createCategoryMutation.mutate(newCategory, {
            onSuccess: () => {
                onClose();
                toast.success(`The finding category has been created.`);
            },
            onError: (err) => toast.error(err),
            onSettled: () => updateNewCategory(emptyCategory),
        });
    };

    return (
        <ModalDialog visible={isOpen} onModalClose={onCancel} title="New finding category"
            footer={
                <>
                    <NativeButton onClick={onCancel}>Cancel</NativeButton>
                    <PrimaryButton
                        type="submit"
                        form="finding_category_form"
                        onClick={onCreateCategoryFormSubmit}
                    >
                        Save
                    </PrimaryButton>
                </>
            }
        >
            <div>
                <div>
                    <FindingCategoryForm
                        category={newCategory}
                        onFormSubmit={onCreateCategoryFormSubmit}
                        categorySetter={updateNewCategory}
                    />
                </div>
            </div>
        </ModalDialog>
    );
};

export default FindingCategoryAddModalDialog;
