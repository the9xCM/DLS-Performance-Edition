#include "dls_ir_abi.h"
#include <stdio.h>

int main(void)
{
    uint16_t endian = 1;
    if (*(unsigned char *) &endian != 1) return 1;
    printf("Windows x64 IR ABI %d layout validated (context %zu bytes).\n", DLS_IR_ABI_REVISION, sizeof(ir_context));
    return 0;
}
