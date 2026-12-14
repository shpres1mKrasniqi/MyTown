import { useEffect, useState, useCallback } from "react";
import * as signalR from "@microsoft/signalr";
import { notificationService } from "../services/notificationService";
import { hubUrl } from "../config/api";

export function useCitizenNotifications() {
    const [notifications, setNotifications] = useState([]);
    const [loading, setLoading] = useState(true);

    const unreadCount = notifications.filter((n) => !n.isRead).length;

    const fetchNotifications = useCallback(async () => {
        try {
            const res = await notificationService.getAll();
            setNotifications(res.data);
        } catch {
            console.error("Gabim gjate marrjes se njoftimeve");
        } finally {
            setLoading(false);
        }
    }, []);

    useEffect(() => {
        fetchNotifications();

        const connection = new signalR.HubConnectionBuilder()
            .withUrl(hubUrl("notifications"))
            .withAutomaticReconnect()
            .build();

        connection.start().then(() => {
            connection.invoke("JoinCitizenGroup").catch(console.error);

            connection.on("ReceiveNotification", async () => {
                await fetchNotifications();
            });

        }).catch((err) => console.error("SignalR error:", err));

        return () => connection.stop();
    }, [fetchNotifications]);

    const markAsRead = async (id) => {
        try {
            await notificationService.markAsRead(id);
            setNotifications((prev) =>
                prev.map((n) => (n.id === id ? { ...n, isRead: true } : n))
            );
        } catch (err) {
            console.log("Gabim gjate leximit:", err);
        }
    };

    const markAllAsRead = async () => {
        try {
            await notificationService.markAllAsRead();
            setNotifications((prev) => prev.map((n) => ({ ...n, isRead: true })));
        } catch (err) {
            console.error("Gabim gjatë shënimit të të gjithave:", err);
        }
    };

    return { notifications, unreadCount, loading, markAsRead, markAllAsRead };
}