// Passive UMDF 2 mouse for desktops whose last USB mouse moves to another KVM host.
// No vendor commands, input injection, keyboard collection or device-wide filters.
#include <windows.h>
#include <wdf.h>
#include <hidport.h>

DRIVER_INITIALIZE DriverEntry;
EVT_WDF_DRIVER_DEVICE_ADD AddMouse;
EVT_WDF_IO_QUEUE_IO_DEVICE_CONTROL MouseControl;

typedef struct { WDFQUEUE pendingReads; } MOUSE_CONTEXT;
WDF_DECLARE_CONTEXT_TYPE_WITH_NAME(MOUSE_CONTEXT, MouseContext)

static const UCHAR report[] = {
    0x05, 0x01, 0x09, 0x02, 0xA1, 0x01, // Generic Desktop / Mouse / Application
    0x09, 0x01, 0xA1, 0x00,             // Pointer / Physical
    0x05, 0x09, 0x19, 0x01, 0x29, 0x03, // Buttons 1..3
    0x15, 0x00, 0x25, 0x01, 0x75, 0x01, 0x95, 0x03, 0x81, 0x02,
    0x75, 0x05, 0x95, 0x01, 0x81, 0x03, // Five bits of padding
    0x05, 0x01, 0x09, 0x30, 0x09, 0x31, // Relative X and Y
    0x15, 0x81, 0x25, 0x7F, 0x75, 0x08, 0x95, 0x02, 0x81, 0x06,
    0xC0, 0xC0
};

static const HID_DESCRIPTOR descriptor = {
    sizeof(HID_DESCRIPTOR), HID_HID_DESCRIPTOR_TYPE, 0x0111, 0, 1,
    { { HID_REPORT_DESCRIPTOR_TYPE, sizeof(report) } }
};
static const HID_DEVICE_ATTRIBUTES attributes = {
    sizeof(HID_DEVICE_ATTRIBUTES), 0, 0xD001, 0x0100, {0}
};

NTSTATUS DriverEntry(PDRIVER_OBJECT driver, PUNICODE_STRING path)
{
    WDF_DRIVER_CONFIG cfg;
    WDF_DRIVER_CONFIG_INIT(&cfg, AddMouse);
    return WdfDriverCreate(driver, path, WDF_NO_OBJECT_ATTRIBUTES, &cfg, WDF_NO_HANDLE);
}

NTSTATUS AddMouse(WDFDRIVER driver, PWDFDEVICE_INIT init)
{
    WDF_OBJECT_ATTRIBUTES attr;
    WDF_IO_QUEUE_CONFIG cfg;
    WDFDEVICE device;
    NTSTATUS status;
    UNREFERENCED_PARAMETER(driver);

    WdfFdoInitSetFilter(init);
    WDF_OBJECT_ATTRIBUTES_INIT_CONTEXT_TYPE(&attr, MOUSE_CONTEXT);
    status = WdfDeviceCreate(&init, &attr, &device);
    if (!NT_SUCCESS(status)) return status;

    // An idle HID mouse has outstanding reads. Let WDF own cancellation and
    // removal instead of completing them repeatedly with fake input.
    WDF_IO_QUEUE_CONFIG_INIT(&cfg, WdfIoQueueDispatchManual);
    cfg.PowerManaged = WdfFalse;
    status = WdfIoQueueCreate(device, &cfg, WDF_NO_OBJECT_ATTRIBUTES,
                              &MouseContext(device)->pendingReads);
    if (!NT_SUCCESS(status)) return status;
    WDF_IO_QUEUE_CONFIG_INIT_DEFAULT_QUEUE(&cfg, WdfIoQueueDispatchParallel);
    cfg.EvtIoDeviceControl = MouseControl;
    return WdfIoQueueCreate(device, &cfg, WDF_NO_OBJECT_ATTRIBUTES, WDF_NO_HANDLE);
}

void MouseControl(WDFQUEUE queue, WDFREQUEST request, size_t outSize, size_t inSize, ULONG code)
{
    NTSTATUS status;
    WDFMEMORY output;
    const void *data;
    size_t length;
    UNREFERENCED_PARAMETER(outSize);
    UNREFERENCED_PARAMETER(inSize);
    switch (code) {
    case IOCTL_HID_GET_DEVICE_DESCRIPTOR:
        data = &descriptor; length = sizeof(descriptor); break;
    case IOCTL_HID_GET_REPORT_DESCRIPTOR:
        data = report; length = sizeof(report); break;
    case IOCTL_HID_GET_DEVICE_ATTRIBUTES:
        data = &attributes; length = sizeof(attributes); break;
    case IOCTL_HID_READ_REPORT:
        status = WdfRequestForwardToIoQueue(request, MouseContext(WdfIoQueueGetDevice(queue))->pendingReads);
        if (!NT_SUCCESS(status)) WdfRequestComplete(request, status);
        return;
    default:
        WdfRequestComplete(request, STATUS_NOT_SUPPORTED);
        return;
    }
    status = WdfRequestRetrieveOutputMemory(request, &output);
    if (NT_SUCCESS(status)) status = WdfMemoryCopyFromBuffer(output, 0, (PVOID)data, length);
    WdfRequestCompleteWithInformation(request, status, NT_SUCCESS(status) ? length : 0);
}
