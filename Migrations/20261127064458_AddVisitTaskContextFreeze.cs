using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MediTrack.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddVisitTaskContextFreeze : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                CREATE OR REPLACE FUNCTION "fn_guard_task_context_after_visit"()
                RETURNS trigger
                LANGUAGE plpgsql
                VOLATILE
                AS $function$
                BEGIN
                    IF (
                        OLD."RepresentativeId" IS DISTINCT FROM NEW."RepresentativeId"
                        OR OLD."CustomerId" IS DISTINCT FROM NEW."CustomerId"
                        OR OLD."ScheduledDate" IS DISTINCT FROM NEW."ScheduledDate"
                    ) AND EXISTS (
                        SELECT 1
                        FROM "Visits" AS visit
                        WHERE visit."CompanyId" = OLD."CompanyId"
                          AND visit."TaskId" = OLD."Id"
                    ) THEN
                        RAISE EXCEPTION 'Task context cannot be changed after a visit has started.'
                            USING ERRCODE = '23514',
                                  CONSTRAINT = 'CK_Tasks_ContextFrozenAfterVisit';
                    END IF;

                    RETURN NEW;
                END;
                $function$;

                CREATE TRIGGER "TR_Tasks_FreezeContextAfterVisit"
                BEFORE UPDATE OF "RepresentativeId", "CustomerId", "ScheduledDate"
                ON "Tasks"
                FOR EACH ROW
                EXECUTE FUNCTION "fn_guard_task_context_after_visit"();

                CREATE OR REPLACE FUNCTION "fn_guard_task_medicine_context_after_visit"()
                RETURNS trigger
                LANGUAGE plpgsql
                VOLATILE
                AS $function$
                DECLARE
                    affected_task record;
                BEGIN
                    IF TG_OP = 'INSERT' THEN
                        PERFORM 1
                        FROM "Tasks"
                        WHERE "CompanyId" = NEW."CompanyId"
                          AND "Id" = NEW."TaskId"
                        FOR UPDATE;

                        IF EXISTS (
                            SELECT 1
                            FROM "Visits"
                            WHERE "CompanyId" = NEW."CompanyId"
                              AND "TaskId" = NEW."TaskId"
                        ) THEN
                            RAISE EXCEPTION 'Task medicines cannot be changed after a visit has started.'
                                USING ERRCODE = '23514',
                                      CONSTRAINT = 'CK_TaskMedicines_ContextFrozenAfterVisit';
                        END IF;

                        RETURN NEW;
                    ELSIF TG_OP = 'DELETE' THEN
                        PERFORM 1
                        FROM "Tasks"
                        WHERE "CompanyId" = OLD."CompanyId"
                          AND "Id" = OLD."TaskId"
                        FOR UPDATE;

                        IF EXISTS (
                            SELECT 1
                            FROM "Visits"
                            WHERE "CompanyId" = OLD."CompanyId"
                              AND "TaskId" = OLD."TaskId"
                        ) THEN
                            RAISE EXCEPTION 'Task medicines cannot be changed after a visit has started.'
                                USING ERRCODE = '23514',
                                      CONSTRAINT = 'CK_TaskMedicines_ContextFrozenAfterVisit';
                        END IF;

                        RETURN OLD;
                    ELSE
                        -- Lock old and new parent tasks in a stable order to serialize with visit start and avoid lock cycles.
                        FOR affected_task IN
                            SELECT parent."CompanyId", parent."TaskId"
                            FROM (
                                VALUES
                                    (OLD."CompanyId", OLD."TaskId"),
                                    (NEW."CompanyId", NEW."TaskId")
                            ) AS parent("CompanyId", "TaskId")
                            GROUP BY parent."CompanyId", parent."TaskId"
                            ORDER BY parent."TaskId", parent."CompanyId"
                        LOOP
                            PERFORM 1
                            FROM "Tasks"
                            WHERE "CompanyId" = affected_task."CompanyId"
                              AND "Id" = affected_task."TaskId"
                            FOR UPDATE;

                            IF EXISTS (
                                SELECT 1
                                FROM "Visits"
                                WHERE "CompanyId" = affected_task."CompanyId"
                                  AND "TaskId" = affected_task."TaskId"
                            ) THEN
                                RAISE EXCEPTION 'Task medicines cannot be changed after a visit has started.'
                                    USING ERRCODE = '23514',
                                          CONSTRAINT = 'CK_TaskMedicines_ContextFrozenAfterVisit';
                            END IF;
                        END LOOP;

                        RETURN NEW;
                    END IF;
                END;
                $function$;

                CREATE TRIGGER "TR_TaskMedicines_FreezeContextAfterVisit"
                BEFORE INSERT OR UPDATE OR DELETE
                ON "TaskMedicines"
                FOR EACH ROW
                EXECUTE FUNCTION "fn_guard_task_medicine_context_after_visit"();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                DROP TRIGGER IF EXISTS "TR_TaskMedicines_FreezeContextAfterVisit" ON "TaskMedicines";
                DROP TRIGGER IF EXISTS "TR_Tasks_FreezeContextAfterVisit" ON "Tasks";
                DROP FUNCTION IF EXISTS "fn_guard_task_medicine_context_after_visit"();
                DROP FUNCTION IF EXISTS "fn_guard_task_context_after_visit"();
                """);
        }
    }
}
