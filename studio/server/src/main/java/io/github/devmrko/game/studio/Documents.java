package io.github.devmrko.game.studio;

import java.time.Instant;
import java.util.*;
import org.springframework.jdbc.core.JdbcTemplate;
import org.springframework.stereotype.Repository;
import org.springframework.transaction.support.TransactionTemplate;
import org.springframework.transaction.PlatformTransactionManager;
import tools.jackson.databind.ObjectMapper;
import org.springframework.http.HttpStatus;
import org.springframework.web.server.ResponseStatusException;

/** Studio-owned domain documents; binary files and credentials never enter job payloads. */
@Repository
public class Documents {
    private final JdbcTemplate jdbc;
    private final ObjectMapper json;
    private final TransactionTemplate tx;
    public Documents(JdbcTemplate jdbc, ObjectMapper json, PlatformTransactionManager manager) {
        this.jdbc=jdbc; this.json=json; tx=new TransactionTemplate(manager);
    }
    public String encode(Object value) { return json.writeValueAsString(value); }
    @SuppressWarnings("unchecked") public Map<String,Object> decode(String value) { return json.readValue(value, Map.class); }
    public Map<String,Object> get(String id, String kind) {
        return jdbc.query("select body, revision from studio_documents where id=? and kind=?", (r,n)-> {
            var value=decode(r.getString(1)); value.put("revision",r.getLong(2)); return value;
        },id,kind).stream().findFirst().orElseThrow(()->new ResponseStatusException(HttpStatus.NOT_FOUND));
    }
    public List<Map<String,Object>> list(String kind, String project) {
        return jdbc.query("select body, revision from studio_documents where kind=? and (?='' or project_id=?) order by created_at desc",(r,n)->{
            var value=decode(r.getString(1)); value.put("revision",r.getLong(2)); return value;
        },kind,project,project);
    }
    public Map<String,Object> job(String requestId) {
        return jdbc.query("select id, status, error_text from foundation_jobs where job_type='studio-image' and payload=?",(r,n)->{
            Map<String,Object> row=new LinkedHashMap<>();row.put("id",r.getString(1));row.put("status",r.getString(2));
            if(r.getString(3)!=null)row.put("recoveryRequired",true);return row;
        },requestId).stream().findFirst().orElse(Map.of("id",requestId,"status","NOT_SUBMITTED"));
    }
    public Map<String,Object> draft(String project,String scope){
        return jdbc.query("select body from studio_drafts where project_id=? and scope=?",(r,n)->decode(r.getString(1)),project,scope).stream().findFirst().orElse(Map.of());
    }
    public Map<String,Object> saveDraft(String project,String scope,Map<String,Object> body){
        jdbc.update("merge into studio_drafts (project_id,scope,body) key(project_id,scope) values(?,?,?)",project,scope,encode(body));return body;
    }
    public Map<String,Object> create(String kind, String project, Map<String,Object> body) {
        var data=new LinkedHashMap<>(body);
        String id=UUID.randomUUID().toString(); data.put("id",id); data.put("createdAt",Instant.now().toString());
        jdbc.update("insert into studio_documents values(?,?,?,?,?,?)",id,kind,project,0,encode(data),System.currentTimeMillis());
        data.put("revision",0L); return data;
    }
    public Map<String,Object> replace(String id, String kind, long revision, Map<String,Object> body) {
        return tx.execute(status->{
            var data=new LinkedHashMap<>(body); data.put("id",id); data.remove("revision");
            if(jdbc.update("update studio_documents set body=?,revision=revision+1 where id=? and kind=? and revision=?",encode(data),id,kind,revision)!=1)
                throw new ResponseStatusException(HttpStatus.CONFLICT,"프로젝트가 변경됐습니다. 다시 열어 주세요.");
            data.put("revision",revision+1); return data;
        });
    }
    public static long revision(Map<String,Object> body) { return ((Number)body.get("revision")).longValue(); }
    public static String text(Map<String,Object> data, String key, int maximum) {
        if(!(data.get(key) instanceof String value)||value.isBlank()||value.length()>maximum)
            throw new ResponseStatusException(HttpStatus.BAD_REQUEST,key+" 입력을 확인해 주세요.");
        return value.strip();
    }
}
