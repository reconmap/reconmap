import secureApiFetch from "services/api";
import { requestEntityPost } from "utilities/requests";

const API_BASE_URL = "/commands";

const requestCommands = (init?: RequestInit) => {
    return secureApiFetch(API_BASE_URL, { ...init, method: "GET" });
};

const requestSchedules = (init?: RequestInit) => {
    return secureApiFetch(`${API_BASE_URL}/schedules`, { ...init, method: "GET" });
};

export const requestCommandSchedulePost = (commandId: number, schedule: Record<string, string>) =>
    requestEntityPost(`${API_BASE_URL}/${commandId}/schedules`, schedule);

const requestCommandOutputPost = (formData: FormData, init?: RequestInit) => {
    return secureApiFetch(`${API_BASE_URL}/outputs`, { ...init, method: "POST", body: formData });
};

const requestCommandScheduleDelete = (commandId: number | string, scheduleId: number) => {
    return secureApiFetch(`${API_BASE_URL}/${commandId}/schedules/${scheduleId}`, { method: "DELETE" });
};

export {
    requestCommands,
    requestSchedules,
    requestCommandOutputPost,
    requestCommandScheduleDelete
};


